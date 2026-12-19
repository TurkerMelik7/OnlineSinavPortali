using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Tests;

/// <summary>Sabit saatli TimeProvider (testlerde zamanı ilerletmek için).</summary>
public class FakeClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
    public void Advance(TimeSpan by) => Now += by;
}

public class RecordingNotifier : IExamEventNotifier
{
    public List<int> Started { get; } = new();
    public List<int> Submitted { get; } = new();
    public List<(int AttemptId, int Answered, int Total)> Progress { get; } = new();
    public Task StudentRegisteredAsync(AppUser user) => Task.CompletedTask;
    public Task ExamStartedAsync(ExamAttempt attempt, int totalQuestions) { Started.Add(attempt.Id); return Task.CompletedTask; }
    public Task AnswerProgressAsync(int attemptId, int answered, int total) { Progress.Add((attemptId, answered, total)); return Task.CompletedTask; }
    public Task ExamSubmittedAsync(ExamAttempt attempt) { Submitted.Add(attempt.Id); return Task.CompletedTask; }
}

/// <summary>Gerçek repository'ler + Sqlite (bellekte) üzerinde servis testleri.</summary>
public sealed class ExamAttemptServiceTests : IDisposable
{
    private const string Student = "student-1";
    private const string Other = "student-2";

    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<ApplicationDbContext> _options;
    private readonly FakeClock _clock = new();
    private readonly RecordingNotifier _notifier = new();

    // Sınav: 3 soru (10, 20, 30 puan), her birinde 3 seçenek; ilk seçenek doğru. Süre 30 dk, geçme notu 50.
    private int _examId;
    private int[] _questionIds = Array.Empty<int>();
    private readonly Dictionary<int, List<int>> _optionIds = new(); // soru -> [doğru, yanlış, yanlış]

    public ExamAttemptServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;

        using var db = new ApplicationDbContext(_options);
        db.Database.EnsureCreated();
        Seed(db);
    }

    public void Dispose() => _connection.Dispose();

    private void Seed(ApplicationDbContext db)
    {
        db.Users.AddRange(NewUser(Student), NewUser(Other));
        var category = new Category { Name = "Kategori" };
        var exam = new Exam { Title = "Sınav", DurationMinutes = 30, PassingScore = 50, Category = category };
        var points = new[] { 10, 20, 30 };
        for (var i = 0; i < 3; i++)
        {
            exam.Questions.Add(new Question
            {
                Text = $"Soru {i + 1}", Points = points[i], Order = i + 1,
                Options =
                {
                    new Option { Text = "Doğru", IsCorrect = true },
                    new Option { Text = "Yanlış 1" },
                    new Option { Text = "Yanlış 2" }
                }
            });
        }
        db.Exams.Add(exam);
        db.SaveChanges();

        _examId = exam.Id;
        _questionIds = exam.Questions.OrderBy(q => q.Order).Select(q => q.Id).ToArray();
        foreach (var q in exam.Questions)
            _optionIds[q.Id] = q.Options.OrderByDescending(o => o.IsCorrect).Select(o => o.Id).ToList();
    }

    private static AppUser NewUser(string id) => new()
    {
        Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(),
        Email = $"{id}@test.com", FullName = id
    };

    // Her çağrı yeni bir DbContext/servis kurar (istek başına kapsam gibi).
    private (ExamAttemptService Service, ApplicationDbContext Db) CreateService()
    {
        var db = new ApplicationDbContext(_options);
        var service = new ExamAttemptService(
            new ExamRepository(db), new ExamAttemptRepository(db), new QuestionRepository(db),
            new ExamScoringService(), _notifier, _clock, NullLogger<ExamAttemptService>.Instance);
        return (service, db);
    }

    private async Task<int> StartAsync(string userId = Student)
    {
        var (service, db) = CreateService();
        using (db)
        {
            var result = await service.StartAsync(userId, _examId);
            Assert.Equal(StartAttemptStatus.Started, result.Status);
            return result.AttemptId!.Value;
        }
    }

    private async Task<SaveAnswerStatus> SaveAsync(int attemptId, int questionId, int? optionId, string userId = Student)
    {
        var (service, db) = CreateService();
        using (db) return await service.SaveAnswerAsync(userId, attemptId, questionId, optionId);
    }

    private async Task<SubmitStatus> SubmitAsync(int attemptId, string userId = Student)
    {
        var (service, db) = CreateService();
        using (db) return await service.SubmitAsync(userId, attemptId);
    }

    private ExamAttempt Load(int attemptId)
    {
        using var db = new ApplicationDbContext(_options);
        return db.ExamAttempts.AsNoTracking().Include(a => a.Answers).Single(a => a.Id == attemptId);
    }

    // ---------- Yönetici bildirimleri ----------

    [Fact]
    public async Task Cevap_kaydi_cevaplanan_ve_toplam_soru_sayisini_bildirir_secim_kaldirinca_azalir()
    {
        var id = await StartAsync();

        await SaveAsync(id, _questionIds[0], _optionIds[_questionIds[0]][0]);
        await SaveAsync(id, _questionIds[1], _optionIds[_questionIds[1]][0]);
        await SaveAsync(id, _questionIds[1], null); // seçimi kaldırmak cevabı boşaltır

        Assert.Equal(new[] { (id, 1, 3), (id, 2, 3), (id, 1, 3) }, _notifier.Progress);
    }

    [Fact]
    public async Task Reddedilen_cevap_ilerleme_bildirmez()
    {
        var id = await StartAsync();

        await SaveAsync(id, _questionIds[0], 999999);          // geçersiz seçenek
        await SaveAsync(id, _questionIds[0], _optionIds[_questionIds[0]][0], Other); // başkasının denemesi

        Assert.Empty(_notifier.Progress);
    }

    // ---------- Başlatma ----------

    [Fact]
    public async Task Baslatma_deneme_olusturur_ve_deadline_sunucuda_hesaplanir()
    {
        var id = await StartAsync();

        var attempt = Load(id);
        Assert.Equal(Student, attempt.UserId);
        Assert.Equal(_clock.Now.UtcDateTime, attempt.StartedAt);
        Assert.Equal(_clock.Now.UtcDateTime.AddMinutes(30), attempt.Deadline);
        Assert.Null(attempt.SubmittedAt);
        Assert.Equal(new[] { id }, _notifier.Started);
    }

    [Fact]
    public async Task Bitis_tarihi_sureden_erkense_deadline_bitis_tarihidir()
    {
        using (var db = new ApplicationDbContext(_options))
        {
            db.Exams.Single().EndDate = _clock.Now.UtcDateTime.AddMinutes(10);
            db.SaveChanges();
        }

        var attempt = Load(await StartAsync());

        Assert.Equal(_clock.Now.UtcDateTime.AddMinutes(10), attempt.Deadline);
    }

    [Fact]
    public async Task Ayni_sinava_ikinci_kez_baslatma_mevcut_denemeyi_dondurur()
    {
        var first = await StartAsync();

        var (service, db) = CreateService();
        using (db)
        {
            var second = await service.StartAsync(Student, _examId);
            Assert.Equal(StartAttemptStatus.AlreadyExists, second.Status);
            Assert.Equal(first, second.AttemptId);
        }

        using var check = new ApplicationDbContext(_options);
        Assert.Equal(1, check.ExamAttempts.Count());
    }

    [Fact]
    public async Task Tarih_araligi_disinda_baslatilamaz()
    {
        using (var db = new ApplicationDbContext(_options))
        {
            db.Exams.Single().StartDate = _clock.Now.UtcDateTime.AddHours(1);
            db.SaveChanges();
        }

        var (service, db2) = CreateService();
        using (db2)
        {
            var result = await service.StartAsync(Student, _examId);
            Assert.Equal(StartAttemptStatus.NotAvailable, result.Status);
            Assert.Contains("başlamadı", result.Message);
        }
    }

    [Fact]
    public async Task Pasif_sinav_baslatilamaz()
    {
        using (var db = new ApplicationDbContext(_options))
        {
            db.Exams.Single().IsActive = false;
            db.SaveChanges();
        }

        var (service, db2) = CreateService();
        using (db2)
            Assert.Equal(StartAttemptStatus.NotAvailable, (await service.StartAsync(Student, _examId)).Status);
    }

    [Fact]
    public async Task Soru_karistirma_aciksa_tum_sorulari_iceren_sira_kaydedilir()
    {
        using (var db = new ApplicationDbContext(_options))
        {
            db.Exams.Single().ShuffleQuestions = true;
            db.SaveChanges();
        }

        var attempt = Load(await StartAsync());

        var saved = attempt.QuestionOrder!.Split(',').Select(int.Parse).OrderBy(x => x);
        Assert.Equal(_questionIds.OrderBy(x => x), saved);
    }

    // ---------- Cevap kaydı ----------

    [Fact]
    public async Task Cevap_kaydedilir_ve_yenisi_oncekini_gunceller()
    {
        var id = await StartAsync();
        var q = _questionIds[0];

        Assert.Equal(SaveAnswerStatus.Saved, await SaveAsync(id, q, _optionIds[q][1]));
        Assert.Equal(SaveAnswerStatus.Saved, await SaveAsync(id, q, _optionIds[q][0]));

        var answers = Load(id).Answers;
        var single = Assert.Single(answers);
        Assert.Equal(_optionIds[q][0], single.SelectedOptionId);
    }

    [Fact]
    public async Task Secimi_kaldirmak_cevabi_bosaltir()
    {
        var id = await StartAsync();
        var q = _questionIds[0];
        await SaveAsync(id, q, _optionIds[q][0]);

        Assert.Equal(SaveAnswerStatus.Saved, await SaveAsync(id, q, null));

        Assert.Null(Assert.Single(Load(id).Answers).SelectedOptionId);
    }

    [Fact]
    public async Task Baskasinin_denemesine_cevap_kaydi_reddedilir()
    {
        var id = await StartAsync();
        var q = _questionIds[0];

        Assert.Equal(SaveAnswerStatus.NotFound, await SaveAsync(id, q, _optionIds[q][0], userId: Other));
        Assert.Empty(Load(id).Answers);
    }

    [Fact]
    public async Task Baska_soruya_ait_sik_reddedilir()
    {
        var id = await StartAsync();
        var q1 = _questionIds[0];
        var q2 = _questionIds[1];

        Assert.Equal(SaveAnswerStatus.InvalidOption, await SaveAsync(id, q1, _optionIds[q2][0]));
        Assert.Empty(Load(id).Answers);
    }

    [Fact]
    public async Task Sinava_ait_olmayan_soru_reddedilir()
    {
        var id = await StartAsync();

        Assert.Equal(SaveAnswerStatus.InvalidQuestion, await SaveAsync(id, 999_999, null));
    }

    [Fact]
    public async Task Sure_dolduktan_sonra_tolerans_icinde_cevap_kabul_edilir_sonra_reddedilir()
    {
        var id = await StartAsync();
        var q = _questionIds[0];

        _clock.Advance(TimeSpan.FromMinutes(30) + TimeSpan.FromSeconds(20)); // Deadline + 20 sn
        Assert.Equal(SaveAnswerStatus.Saved, await SaveAsync(id, q, _optionIds[q][0]));

        _clock.Advance(TimeSpan.FromSeconds(20)); // Deadline + 40 sn > tolerans
        Assert.Equal(SaveAnswerStatus.TimeExpired, await SaveAsync(id, q, _optionIds[q][1]));

        // Reddedilen cevap kaydı değiştirmez; deneme otomatik kapanır.
        var attempt = Load(id);
        Assert.Equal(_optionIds[q][0], Assert.Single(attempt.Answers).SelectedOptionId);
        Assert.NotNull(attempt.SubmittedAt);
    }

    [Fact]
    public async Task Teslimden_sonra_cevap_kaydi_reddedilir()
    {
        var id = await StartAsync();
        await SubmitAsync(id);

        var q = _questionIds[0];
        Assert.Equal(SaveAnswerStatus.AlreadySubmitted, await SaveAsync(id, q, _optionIds[q][0]));
    }

    // ---------- Teslim ----------

    [Fact]
    public async Task Teslim_puanlar_ve_sonuc_alanlarini_yazar()
    {
        var id = await StartAsync();
        await SaveAsync(id, _questionIds[0], _optionIds[_questionIds[0]][0]); // doğru (10)
        await SaveAsync(id, _questionIds[1], _optionIds[_questionIds[1]][1]); // yanlış (20)
        // 3. soru boş (30)
        _clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(SubmitStatus.Submitted, await SubmitAsync(id));

        var attempt = Load(id);
        Assert.Equal(_clock.Now.UtcDateTime, attempt.SubmittedAt);
        Assert.Equal(10, attempt.Score);
        Assert.Equal(60, attempt.TotalPoints);
        Assert.Equal(1, attempt.CorrectCount);
        Assert.Equal(1, attempt.WrongCount);
        Assert.Equal(1, attempt.EmptyCount);
        Assert.False(attempt.IsPassed); // 10/60 < %50
        Assert.False(attempt.IsAutoSubmitted); // süre dolmadan elle teslim
        Assert.Equal(new[] { id }, _notifier.Submitted);
    }

    [Fact]
    public async Task Tum_dogru_cevaplayan_gecer()
    {
        var id = await StartAsync();
        foreach (var q in _questionIds) await SaveAsync(id, q, _optionIds[q][0]);

        await SubmitAsync(id);

        var attempt = Load(id);
        Assert.Equal(60, attempt.Score);
        Assert.True(attempt.IsPassed);
    }

    [Fact]
    public async Task Iki_kez_teslim_edilemez_ilk_sonuc_korunur()
    {
        var id = await StartAsync();
        var q = _questionIds[2]; // 30 puan
        await SaveAsync(id, q, _optionIds[q][0]);

        Assert.Equal(SubmitStatus.Submitted, await SubmitAsync(id));
        var first = Load(id);

        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(SubmitStatus.AlreadySubmitted, await SubmitAsync(id));

        var second = Load(id);
        Assert.Equal(first.SubmittedAt, second.SubmittedAt);
        Assert.Equal(first.Score, second.Score);
        Assert.Single(_notifier.Submitted); // bildirim bir kez
    }

    [Fact]
    public async Task Baskasinin_denemesi_teslim_edilemez()
    {
        var id = await StartAsync();

        Assert.Equal(SubmitStatus.NotFound, await SubmitAsync(id, userId: Other));
        Assert.Null(Load(id).SubmittedAt);
    }

    // ---------- Süresi dolanın otomatik kapanması ----------

    [Fact]
    public async Task Suresi_dolan_deneme_otomatik_puanlanip_kapanir_teslim_zamani_deadline_olur()
    {
        var id = await StartAsync();
        var q = _questionIds[1]; // 20 puan
        await SaveAsync(id, q, _optionIds[q][0]);
        var deadline = Load(id).Deadline;

        _clock.Advance(TimeSpan.FromHours(2));
        var (service, db) = CreateService();
        using (db) Assert.Equal(1, await service.FinalizeExpiredAsync(Student));

        var attempt = Load(id);
        Assert.Equal(deadline, attempt.SubmittedAt);
        Assert.True(attempt.IsAutoSubmitted); // süre dolduğu için otomatik kapandı
        Assert.Equal(20, attempt.Score);
        Assert.Equal(60, attempt.TotalPoints);
        Assert.Equal(1, attempt.CorrectCount);
        Assert.Equal(2, attempt.EmptyCount);
    }

    [Fact]
    public async Task Suresi_dolmamis_deneme_otomatik_kapanmaz()
    {
        var id = await StartAsync();
        _clock.Advance(TimeSpan.FromMinutes(10));

        var (service, db) = CreateService();
        using (db) Assert.Equal(0, await service.FinalizeExpiredAsync());

        Assert.Null(Load(id).SubmittedAt);
    }

    [Fact]
    public async Task Sahibi_denemeyi_actiginda_suresi_dolmussa_otomatik_kapatilir()
    {
        var id = await StartAsync();
        _clock.Advance(TimeSpan.FromHours(1));

        var (service, db) = CreateService();
        using (db)
        {
            var attempt = await service.GetOwnedAttemptAsync(Student, id);
            Assert.NotNull(attempt!.SubmittedAt);
            Assert.Null(await service.GetOwnedAttemptAsync(Other, id)); // başkası göremez
        }
    }
}
