using OnlineSinavPortali.Cli;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Tests;

public class DemoDataTests
{
    private static readonly DateTime Now = new(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
    private static readonly IExamScoringService Scoring = new ExamScoringService();

    private static IEnumerable<DemoExam> AllExams => DemoData.Categories.SelectMany(c => c.Exams);

    // ---------- İçerik geçerliliği ----------

    [Fact]
    public void Kategori_sinav_ve_soru_sayilari_istenen_araliktadir()
    {
        Assert.InRange(DemoData.Categories.Length, 4, 5);
        Assert.All(DemoData.Categories, c => Assert.InRange(c.Exams.Length, 1, 2));
        Assert.InRange(AllExams.Count(), 6, 8);
        Assert.All(AllExams, e => Assert.InRange(e.Questions.Length, 5, 10));
        Assert.InRange(DemoData.Students.Length, 6, 8);
    }

    [Fact]
    public void Her_soruda_bes_dolu_secenek_ve_gecerli_tek_dogru_vardir()
    {
        foreach (var q in AllExams.SelectMany(e => e.Questions))
        {
            Assert.Equal(5, q.Options.Length);
            Assert.All(q.Options, o => Assert.False(string.IsNullOrWhiteSpace(o)));
            Assert.Equal(q.Options.Length, q.Options.Distinct().Count()); // aynı şık iki kez yazılmamış
            Assert.InRange(q.CorrectIndex, 0, 4);
            Assert.InRange(q.Points, 1, 100);
        }
    }

    [Fact]
    public void Alan_uzunluklari_veritabani_sinirlarini_asmaz()
    {
        Assert.All(DemoData.Categories, c => { Assert.InRange(c.Name.Length, 1, 100); Assert.InRange(c.Description.Length, 1, 500); });
        Assert.All(AllExams, e =>
        {
            Assert.InRange(e.Title.Length, 1, 150);
            Assert.InRange(e.Description.Length, 1, 1000);
            Assert.InRange(e.DurationMinutes, 1, 600);
            Assert.InRange(e.PassingScore, 0, 100);
            Assert.All(e.Questions, q => { Assert.InRange(q.Text.Length, 1, 2000); Assert.All(q.Options, o => Assert.InRange(o.Length, 1, 500)); });
        });
        Assert.Equal(AllExams.Count(), AllExams.Select(e => e.Title).Distinct().Count());
        Assert.Equal(DemoData.Students.Length, DemoData.Students.Select(s => s.UserName).Distinct().Count());
    }

    [Fact]
    public void Sinav_durumlari_cesitlidir_ve_dogru_aciklanmistir()
    {
        Assert.Contains(AllExams, e => e.Window == DemoWindow.Upcoming && e.IsActive);   // "Yakında"
        Assert.Contains(AllExams, e => e.Window == DemoWindow.Closed);                   // süresi dolmuş
        Assert.Contains(AllExams, e => !e.IsActive);                                     // pasif
        Assert.Contains(AllExams, e => e.IsActive && e.Window is DemoWindow.Always or DemoWindow.Running); // açık
        Assert.True(AllExams.Count(e => e.ShuffleQuestions || e.ShuffleOptions) >= 2);   // karıştırma açık olanlar
    }

    [Fact]
    public void Demo_ogrenci_eposta_alani_ornek_com_ve_parola_koda_yazilmamistir()
    {
        Assert.Equal("ornek.com", DemoData.EmailDomain);
        Assert.All(DemoData.Students, s => Assert.Matches(@"^demo\d+$", s.UserName));
        // Parola alanı/özelliği bulunmamalı: yalnızca komut çalışırken gizli girilir.
        Assert.DoesNotContain(typeof(DemoStudent).GetProperties(), p => p.Name.Contains("Password", StringComparison.OrdinalIgnoreCase));
    }

    // ---------- Üretilen denemeler ----------

    private static Exam ToExam(DemoExam demo, DateTime? start = null, DateTime? end = null)
    {
        var exam = new Exam
        {
            Id = 1, Title = demo.Title, DurationMinutes = demo.DurationMinutes, PassingScore = demo.PassingScore,
            ShuffleQuestions = demo.ShuffleQuestions, StartDate = start, EndDate = end
        };
        var id = 100;
        for (var i = 0; i < demo.Questions.Length; i++)
        {
            var q = new Question { Id = ++id, Text = demo.Questions[i].Text, Points = demo.Questions[i].Points, Order = i + 1 };
            for (var k = 0; k < 5; k++)
                q.Options.Add(new Option { Id = ++id, Text = demo.Questions[i].Options[k], IsCorrect = k == demo.Questions[i].CorrectIndex });
            exam.Questions.Add(q);
        }
        return exam;
    }

    private static AppUser UserOf(DemoStudent s) => new() { Id = s.UserName, UserName = s.UserName, FullName = s.FullName, CreatedAt = Now.AddDays(-s.RegisteredDaysAgo) };

    [Fact]
    public void Uretilen_deneme_tutarlidir_ve_puan_puanlama_servisiyle_ayni_cikar()
    {
        var demo = AllExams.First(e => e.Title == "SQL Temelleri");
        var exam = ToExam(demo);
        var student = DemoData.Students[0];

        var attempt = DemoAttemptFactory.Create(exam, UserOf(student), student, sequence: 1, Now, new Random(1), Scoring);

        Assert.NotNull(attempt);
        Assert.NotNull(attempt!.SubmittedAt);
        Assert.InRange(attempt.StartedAt, Now.AddDays(-14), Now);
        Assert.True(attempt.StartedAt >= UserOf(student).CreatedAt);
        Assert.Equal(attempt.StartedAt.AddMinutes(demo.DurationMinutes), attempt.Deadline);
        Assert.True(attempt.SubmittedAt <= attempt.Deadline);
        Assert.Equal(exam.Questions.Count, attempt.CorrectCount + attempt.WrongCount + attempt.EmptyCount);
        Assert.Equal(exam.Questions.Sum(q => q.Points), attempt.TotalPoints);

        // Kayıtlı cevaplardan bağımsız yeniden puanlama aynı sonucu vermeli.
        var answers = attempt.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);
        var again = Scoring.Score(exam.Questions.Select(q => new ScoringQuestion(q.Id, q.Points, q.Options.Single(o => o.IsCorrect).Id)).ToList(), answers, exam.PassingScore);
        Assert.Equal((again.Score, again.CorrectCount, again.WrongCount, again.EmptyCount, again.IsPassed),
            (attempt.Score, attempt.CorrectCount, attempt.WrongCount, attempt.EmptyCount, attempt.IsPassed));
    }

    [Fact]
    public void Otomatik_teslimde_teslim_zamani_son_teslim_anidir_ve_sorularin_bir_kismi_bostur()
    {
        var exam = ToExam(AllExams.First(e => e.Title == "SQL Temelleri"));
        var student = DemoData.Students[1];

        var attempt = DemoAttemptFactory.Create(exam, UserOf(student), student, sequence: 3, Now, new Random(2), Scoring)!;

        Assert.True(DemoAttemptFactory.IsAutoSubmitted(3));
        Assert.True(attempt.IsAutoSubmitted);
        Assert.Equal(attempt.Deadline, attempt.SubmittedAt);
        Assert.True(attempt.EmptyCount >= exam.Questions.Count - (int)Math.Ceiling(exam.Questions.Count * 0.6));
    }

    [Fact]
    public void Elle_teslimde_teslim_son_teslim_anindan_once_olur()
    {
        var exam = ToExam(AllExams.First(e => e.Title == "SQL Temelleri"));
        var student = DemoData.Students[2];

        var attempt = DemoAttemptFactory.Create(exam, UserOf(student), student, sequence: 1, Now, new Random(3), Scoring)!;

        Assert.False(attempt.IsAutoSubmitted);
        Assert.True(attempt.SubmittedAt < attempt.Deadline);
    }

    [Fact]
    public void Tarih_araligi_disinda_kalan_sinav_icin_deneme_uretilmez_ve_kapanmis_sinavda_aralik_icinde_kalir()
    {
        var student = DemoData.Students[0];
        var demo = AllExams.First(e => e.Title == "SQL Temelleri");

        var upcoming = ToExam(demo, start: Now.AddDays(3), end: Now.AddDays(10));
        Assert.Null(DemoAttemptFactory.Create(upcoming, UserOf(student), student, 1, Now, new Random(4), Scoring));

        var closed = ToExam(demo, start: Now.AddDays(-30), end: Now.AddDays(-2));
        var attempt = DemoAttemptFactory.Create(closed, UserOf(student), student, 1, Now, new Random(4), Scoring)!;
        Assert.True(attempt.Deadline <= closed.EndDate);
    }

    [Fact]
    public void Ayni_tohumla_ayni_deneme_uretilir_ve_ogrenci_seviyesi_ortalamayi_etkiler()
    {
        var exam = ToExam(AllExams.First(e => e.Title == "Genel Kültür Testi"));
        var strong = DemoData.Students.OrderByDescending(s => s.Skill).First();
        var weak = DemoData.Students.OrderBy(s => s.Skill).First();

        double Average(DemoStudent s) => Enumerable.Range(1, 60)
            .Select(seed => DemoAttemptFactory.Create(exam, UserOf(s), s, 1, Now, new Random(seed), Scoring)!)
            .Average(a => a.Score * 100.0 / a.TotalPoints);

        var a1 = DemoAttemptFactory.Create(exam, UserOf(strong), strong, 1, Now, new Random(9), Scoring)!;
        var a2 = DemoAttemptFactory.Create(exam, UserOf(strong), strong, 1, Now, new Random(9), Scoring)!;
        Assert.Equal((a1.StartedAt, a1.Score, a1.QuestionOrder), (a2.StartedAt, a2.Score, a2.QuestionOrder));
        Assert.True(Average(strong) > Average(weak) + 20);
    }
}

public class RoleDisplayTests
{
    [Theory]
    [InlineData("Admin", "Yönetici")]
    [InlineData("Ogrenci", "Öğrenci")]
    [InlineData("Egitmen", "Egitmen")]       // özel roller olduğu gibi görünür
    [InlineData("admin", "admin")]           // yalnızca sistem rollerinin kesin adı eşlenir
    [InlineData(null, "")]
    public void Rol_adi_arayuz_icin_turkceye_cevrilir(string? role, string expected) =>
        Assert.Equal(expected, RoleDisplay.Name(role));
}
