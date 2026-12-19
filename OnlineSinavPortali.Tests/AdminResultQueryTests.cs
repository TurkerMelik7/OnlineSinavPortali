using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Areas.Admin.Models;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Tests;

/// <summary>Yönetici sonuç sorguları (arama, durum filtresi, özetler) gerçek repository + Sqlite üzerinde.</summary>
public sealed class AdminResultQueryTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _db;
    private readonly ExamAttemptRepository _repo;
    private int _exam1, _exam2;

    public AdminResultQueryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        Seed();
        _repo = new ExamAttemptRepository(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static AppUser U(string id, string name) =>
        new() { Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@t.com", FullName = name };

    private void Seed()
    {
        _db.Users.AddRange(U("ali", "Ali Yılmaz"), U("ayse", "Ayşe Demir"), U("can", "Can Er"));
        var cat = new Category { Name = "K" };
        var e1 = new Exam { Title = "Sınav 1", DurationMinutes = 30, PassingScore = 50, Category = cat };
        var e2 = new Exam { Title = "Sınav 2", DurationMinutes = 30, PassingScore = 50, Category = cat };
        e1.Questions.Add(new Question { Text = "S", Points = 10, Order = 1, Options = { new Option { Text = "a", IsCorrect = true } } });
        _db.Exams.AddRange(e1, e2);
        _db.SaveChanges();
        _exam1 = e1.Id;
        _exam2 = e2.Id;

        // sınav 1: ali %100 geçti (süre dolmadan), ayşe %20 kaldı (süre dolunca otomatik), can devam ediyor
        _db.ExamAttempts.AddRange(
            Attempt("ali", _exam1, Now.AddHours(-5), submittedAt: Now.AddHours(-4.8), deadline: Now.AddHours(-4.5), score: 10, total: 10, passed: true),
            Attempt("ayse", _exam1, Now.AddHours(-4), submittedAt: Now.AddHours(-3.5), deadline: Now.AddHours(-3.5), score: 2, total: 10, passed: false),
            Attempt("can", _exam1, Now.AddMinutes(-5), submittedAt: null, deadline: Now.AddMinutes(25), score: 0, total: 0, passed: false),
            // sınav 2: ali %60 geçti
            Attempt("ali", _exam2, Now.AddHours(-1), submittedAt: Now.AddHours(-0.9), deadline: Now.AddHours(-0.5), score: 6, total: 10, passed: true));
        _db.SaveChanges();
    }

    private static ExamAttempt Attempt(string user, int examId, DateTime started, DateTime? submittedAt, DateTime deadline, int score, int total, bool passed) =>
        new() { UserId = user, ExamId = examId, StartedAt = started, SubmittedAt = submittedAt, Deadline = deadline, Score = score, TotalPoints = total, IsPassed = passed };

    [Fact]
    public async Task Liste_en_yeni_ustte_ve_tum_denemeleri_kapsar()
    {
        var result = await _repo.SearchAsync(new AttemptSearchCriteria(null, null, AttemptStatusFilter.All));

        Assert.Equal(4, result.TotalCount);
        Assert.Equal(new[] { "can", "ali", "ayse", "ali" }, result.Items.Select(a => a.UserId));
        Assert.All(result.Items, a => { Assert.NotNull(a.User); Assert.NotNull(a.Exam); });
    }

    [Fact]
    public async Task Sinav_ogrenci_ve_durum_filtreleri_calisir()
    {
        var byExam = await _repo.SearchAsync(new AttemptSearchCriteria(_exam2, null, AttemptStatusFilter.All));
        var byStudent = await _repo.SearchAsync(new AttemptSearchCriteria(null, "Demir", AttemptStatusFilter.All));
        var inProgress = await _repo.SearchAsync(new AttemptSearchCriteria(null, null, AttemptStatusFilter.InProgress));
        var submitted = await _repo.SearchAsync(new AttemptSearchCriteria(null, null, AttemptStatusFilter.Submitted));
        var auto = await _repo.SearchAsync(new AttemptSearchCriteria(null, null, AttemptStatusFilter.AutoSubmitted));

        Assert.Equal("ali", Assert.Single(byExam.Items).UserId);
        Assert.Equal("ayse", Assert.Single(byStudent.Items).UserId);
        Assert.Equal("can", Assert.Single(inProgress.Items).UserId);
        Assert.Equal(2, submitted.TotalCount);                       // ali'nin iki denemesi (süre dolmadan)
        Assert.Equal("ayse", Assert.Single(auto.Items).UserId);      // SubmittedAt == Deadline
    }

    [Fact]
    public async Task Sayfalama_ve_tum_sonuclar_ayri_calisir()
    {
        var page1 = await _repo.SearchAsync(new AttemptSearchCriteria(null, null, AttemptStatusFilter.All, 1, 3));
        var page2 = await _repo.SearchAsync(new AttemptSearchCriteria(null, null, AttemptStatusFilter.All, 2, 3));
        var all = await _repo.SearchAllAsync(new AttemptSearchCriteria(null, null, AttemptStatusFilter.All, 1, 3));

        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(3, page1.Items.Count);
        Assert.Single(page2.Items);
        Assert.Equal(4, all.Count); // dışa aktarma sayfa boyutundan etkilenmez
    }

    [Fact]
    public async Task Sinav_ozetleri_yalnizca_teslim_edilenleri_sayar()
    {
        var summaries = await _repo.GetSummariesByExamAsync();

        var s1 = summaries[_exam1];
        Assert.Equal(2, s1.SubmittedCount);          // can devam ediyor, sayılmaz
        Assert.Equal(60, s1.AveragePercentage);      // (%100 + %20) / 2
        Assert.Equal(1, s1.PassedCount);
        Assert.Equal(50, s1.PassRate);
        Assert.Equal(60, summaries[_exam2].AveragePercentage);
    }

    [Fact]
    public async Task Genel_ortalama_son_teslimler_ve_sinavdaki_ogrenci_sayisi()
    {
        var average = await _repo.GetOverallAveragePercentageAsync();
        var recent = await _repo.GetRecentSubmittedAsync(2);
        var inExam = await _repo.CountStudentsInProgressAsync(Now);
        var inExamLater = await _repo.CountStudentsInProgressAsync(Now.AddHours(1)); // can'ın süresi dolmuş olur

        Assert.Equal(60, average);                    // (100 + 20 + 60) / 3
        Assert.Equal(new[] { "ali", "ayse" }, recent.Select(a => a.UserId)); // teslim zamanına göre: ali/sınav 2 (-0,9 sa), ayşe (-3,5 sa)
        Assert.Equal(1, inExam);
        Assert.Equal(0, inExamLater);
    }

    [Fact]
    public void Sonuc_etiketleri_teslim_edilmemis_denemede_bos_doner()
    {
        Assert.Equal(string.Empty, ResultLabels.Verdict(false, false));
        Assert.Equal("Geçti", ResultLabels.Verdict(true, true));
        Assert.Equal("Kaldı", ResultLabels.Verdict(true, false));
        Assert.Equal("Devam ediyor", ResultLabels.Status(AdminAttemptStatus.InProgress));
    }
}
