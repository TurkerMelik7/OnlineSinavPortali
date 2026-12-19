using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using OnlineSinavPortali.Hubs;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Tests;

// ---------- Sahte SignalR bileşenleri ----------

/// <summary>Gönderilen her mesajı (hedef, yöntem, argümanlar) kaydeden sahte hub bağlamı.</summary>
public sealed class FakeHubContext : IHubContext<AdminHub>
{
    public record Message(string Target, string Method, object?[] Args);

    public List<Message> Sent { get; } = new();

    /// <summary>true ise her gönderim istisna fırlatır (SignalR çökmesini taklit eder).</summary>
    public bool Throw { get; set; }

    public IHubClients Clients => new FakeClients(this);
    public IGroupManager Groups => new FakeGroups();

    public IEnumerable<Message> To(string group) => Sent.Where(m => m.Target == group);
    public IEnumerable<string> Methods(string group) => To(group).Select(m => m.Method);

    private sealed class FakeProxy(FakeHubContext owner, string target) : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            if (owner.Throw) throw new InvalidOperationException("SignalR çöktü");
            owner.Sent.Add(new Message(target, method, args));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeClients(FakeHubContext owner) : IHubClients
    {
        public IClientProxy All => new FakeProxy(owner, "*all*");
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => new FakeProxy(owner, "*allexcept*");
        public IClientProxy Client(string connectionId) => new FakeProxy(owner, "client:" + connectionId);
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => new FakeProxy(owner, "*clients*");
        public IClientProxy Group(string groupName) => new FakeProxy(owner, groupName);
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => new FakeProxy(owner, "*groupexcept*");
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => new FakeProxy(owner, "*groups*");
        public IClientProxy User(string userId) => new FakeProxy(owner, "user:" + userId);
        public IClientProxy Users(IReadOnlyList<string> userIds) => new FakeProxy(owner, "*users*");
    }

    private sealed class FakeGroups : IGroupManager
    {
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

/// <summary>Elle ilerletilen saat; zamanlayıcılar yalnızca Fire() ile tetiklenir.</summary>
public sealed class ManualTimeProvider : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    public List<ManualTimer> Timers { get; } = new();

    public override DateTimeOffset GetUtcNow() => Now;
    public void Advance(TimeSpan by) => Now += by;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(callback, state, dueTime);
        Timers.Add(timer);
        return timer;
    }

    public sealed class ManualTimer(TimerCallback callback, object? state, TimeSpan dueTime) : ITimer
    {
        public TimeSpan DueTime { get; private set; } = dueTime;
        public bool Disposed { get; private set; }
        public void Fire() { if (!Disposed) callback(state); }
        public bool Change(TimeSpan due, TimeSpan period) { DueTime = due; return true; }
        public void Dispose() => Disposed = true;
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
    }
}

public sealed class StubStats : IDashboardStatsService
{
    public bool Fail { get; set; }
    public DashboardStats Value { get; set; } = new(7, 12, 3, 66.7);
    public Task<DashboardStats> GetAsync() => Fail ? throw new InvalidOperationException("DB çöktü") : Task.FromResult(Value);
}

// ---------- Testler ----------

public class SignalRExamEventNotifierTests
{
    private const string Group = AdminHub.AdminsGroup;

    private readonly FakeHubContext _hub = new();
    private readonly ManualTimeProvider _time = new();
    private readonly StubStats _stats = new();
    private readonly AnswerProgressThrottle _throttle;
    private readonly SignalRExamEventNotifier _notifier;

    public SignalRExamEventNotifierTests()
    {
        _throttle = new AnswerProgressThrottle(_time, NullLogger<AnswerProgressThrottle>.Instance, TimeSpan.FromSeconds(3));
        _notifier = new SignalRExamEventNotifier(_hub, _stats, _throttle, _time, NullLogger<SignalRExamEventNotifier>.Instance);
    }

    private ExamAttempt Attempt(DateTime? submittedAt = null, int score = 20, int total = 25, bool passed = true) => new()
    {
        Id = 5,
        UserId = "u1",
        User = new AppUser { Id = "u1", UserName = "ayse", FullName = "Ayşe Yılmaz" },
        ExamId = 9,
        Exam = new Exam { Id = 9, Title = "Bilgisayar", Category = new Category { Name = "Bilişim" } },
        StartedAt = new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc),
        Deadline = new DateTime(2026, 12, 20, 9, 30, 0, DateTimeKind.Utc),
        SubmittedAt = submittedAt,
        Score = score,
        TotalPoints = total,
        IsPassed = passed
    };

    private T Payload<T>(string method) => Assert.IsType<T>(Assert.Single(_hub.To(Group), m => m.Method == method).Args[0]);

    // ---------- Doğru grup, doğru olay, doğru yük ----------

    [Fact]
    public async Task Ogrenci_kaydi_Admins_grubuna_StudentRegistered_ve_StatsChanged_gonderir()
    {
        var user = new AppUser { Id = "u1", UserName = "ayse", FullName = "Ayşe Yılmaz", CreatedAt = new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc) };

        await _notifier.StudentRegisteredAsync(user);

        Assert.Equal(new[] { "StudentRegistered", "StatsChanged" }, _hub.Methods(Group));
        var e = Payload<StudentRegisteredEvent>("StudentRegistered");
        Assert.Equal(("u1", "Ayşe Yılmaz", "ayse"), (e.UserId, e.FullName, e.UserName));
        Assert.Equal(new DateTime(2026, 12, 20, 12, 0, 0), e.At); // UTC 09:00 → Türkiye 12:00
    }

    [Fact]
    public async Task Sinav_baslama_ogrenci_sinav_ve_turkiye_saatiyle_zamanlari_tasir()
    {
        await _notifier.ExamStartedAsync(Attempt(), totalQuestions: 25);

        Assert.Equal(new[] { "ExamStarted", "StatsChanged" }, _hub.Methods(Group));
        var e = Payload<ExamStartedEvent>("ExamStarted");
        Assert.Equal((5, "Ayşe Yılmaz", "Bilgisayar", 25, 0), (e.AttemptId, e.StudentName, e.ExamTitle, e.TotalQuestions, e.Answered));
        Assert.Equal(new DateTime(2026, 12, 20, 12, 0, 0), e.StartedAt);
        Assert.Equal(new DateTime(2026, 12, 20, 12, 30, 0), e.Deadline);
        Assert.Equal(1800, e.RemainingSeconds);
    }

    [Fact]
    public async Task Teslim_puan_yuzde_sonuc_ve_otomatik_bilgisini_tasir()
    {
        var manual = Attempt(submittedAt: new DateTime(2026, 12, 20, 9, 10, 0, DateTimeKind.Utc), score: 20, total: 25);
        var auto = Attempt(submittedAt: new DateTime(2026, 12, 20, 9, 30, 0, DateTimeKind.Utc), score: 5, total: 25, passed: false);

        await _notifier.ExamSubmittedAsync(manual);
        var first = Payload<ExamSubmittedEvent>("ExamSubmitted");
        _hub.Sent.Clear();
        await _notifier.ExamSubmittedAsync(auto);
        var second = Payload<ExamSubmittedEvent>("ExamSubmitted");

        Assert.Equal((20, 25, 80.0, true, false), (first.Score, first.TotalPoints, first.Percentage, first.IsPassed, first.IsAutoSubmitted));
        Assert.Equal(new DateTime(2026, 12, 20, 12, 10, 0), first.SubmittedAt);
        Assert.Equal("Bilişim", first.CategoryName);
        Assert.Equal((20.0, false, true), (second.Percentage, second.IsPassed, second.IsAutoSubmitted)); // süre doldu → otomatik
    }

    [Fact]
    public async Task StatsChanged_guncel_sayaclari_tasir()
    {
        await _notifier.ExamSubmittedAsync(Attempt(submittedAt: new DateTime(2026, 12, 20, 9, 10, 0, DateTimeKind.Utc)));

        var stats = Payload<DashboardStats>("StatsChanged");
        Assert.Equal(new DashboardStats(7, 12, 3, 66.7), stats);
    }

    [Fact]
    public async Task Hicbir_mesaj_Admins_grubu_disina_gonderilmez()
    {
        await _notifier.StudentRegisteredAsync(new AppUser { Id = "u", FullName = "A", UserName = "a" });
        await _notifier.ExamStartedAsync(Attempt(), 5);
        await _notifier.AnswerProgressAsync(5, 1, 5);
        await _notifier.ExamSubmittedAsync(Attempt(submittedAt: DateTime.UtcNow));

        Assert.NotEmpty(_hub.Sent);
        Assert.All(_hub.Sent, m => Assert.Equal(Group, m.Target));
    }

    // ---------- Hata öğrenci akışını bozmaz ----------

    [Fact]
    public async Task SignalR_cokerse_hicbir_yontem_istisna_firlatmaz()
    {
        _hub.Throw = true;

        await _notifier.StudentRegisteredAsync(new AppUser { Id = "u", FullName = "A", UserName = "a" });
        await _notifier.ExamStartedAsync(Attempt(), 5);
        await _notifier.AnswerProgressAsync(5, 1, 5);
        await _notifier.ExamSubmittedAsync(Attempt(submittedAt: DateTime.UtcNow));
    }

    [Fact]
    public async Task Sayac_sorgusu_cokerse_istisna_firlatmaz_ve_ana_olay_yine_gider()
    {
        _stats.Fail = true;

        await _notifier.ExamStartedAsync(Attempt(), 5);

        Assert.Equal(new[] { "ExamStarted" }, _hub.Methods(Group));
    }

    // ---------- AnswerProgress kısıtlaması ----------

    [Fact]
    public async Task Ilk_ilerleme_hemen_gider_aralik_icindekiler_birlestirilir_ve_son_deger_aralik_sonunda_gider()
    {
        await _notifier.AnswerProgressAsync(5, 1, 10);
        await _notifier.AnswerProgressAsync(5, 2, 10);
        await _notifier.AnswerProgressAsync(5, 3, 10);

        // Yalnızca ilki gitti; sonuncusu bekliyor.
        Assert.Equal(new[] { new AnswerProgressEvent(5, 1, 10) }, _hub.To(Group).Select(m => m.Args[0]));
        var timer = Assert.Single(_time.Timers);

        _time.Advance(TimeSpan.FromSeconds(3));
        timer.Fire();
        await Task.Delay(50); // zamanlayıcı geri çağrısı arka planda gönderir

        Assert.Equal(new[] { new AnswerProgressEvent(5, 1, 10), new AnswerProgressEvent(5, 3, 10) },
            _hub.To(Group).Select(m => (AnswerProgressEvent)m.Args[0]!));
    }

    [Fact]
    public async Task Aralik_gectikten_sonraki_ilerleme_yeniden_hemen_gider()
    {
        await _notifier.AnswerProgressAsync(5, 1, 10);
        _time.Advance(TimeSpan.FromSeconds(4));
        await _notifier.AnswerProgressAsync(5, 2, 10);

        Assert.Equal(2, _hub.To(Group).Count());
        Assert.Empty(_time.Timers);
    }

    [Fact]
    public async Task Kisitlama_denemeye_ozeldir()
    {
        await _notifier.AnswerProgressAsync(5, 1, 10);
        await _notifier.AnswerProgressAsync(6, 1, 10);

        Assert.Equal(2, _hub.To(Group).Count());
    }

    [Fact]
    public async Task Teslimden_sonra_bekleyen_ilerleme_gonderilmez()
    {
        await _notifier.AnswerProgressAsync(5, 1, 10);
        await _notifier.AnswerProgressAsync(5, 2, 10); // beklemede
        var timer = Assert.Single(_time.Timers);

        await _notifier.ExamSubmittedAsync(Attempt(submittedAt: new DateTime(2026, 12, 20, 9, 1, 0, DateTimeKind.Utc)));
        timer.Fire();
        await Task.Delay(50);

        Assert.Equal(1, _hub.To(Group).Count(m => m.Method == "AnswerProgress")); // yalnızca ilki
        Assert.True(timer.Disposed);
    }
}

public class AdminHubTests
{
    [Fact]
    public void Hub_yalnizca_Admin_rolune_aciktir()
    {
        var attribute = typeof(AdminHub).GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal("Admin", attribute!.Roles);
    }

    [Fact]
    public async Task Baglanan_yonetici_Admins_grubuna_eklenir()
    {
        var groups = new RecordingGroups();
        var hub = new AdminHub
        {
            Context = new FakeCallerContext("conn-1"),
            Groups = groups
        };

        await hub.OnConnectedAsync();

        Assert.Equal(new[] { ("conn-1", "Admins") }, groups.Added);
    }

    private sealed class RecordingGroups : IGroupManager
    {
        public List<(string ConnectionId, string Group)> Added { get; } = new();
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        {
            Added.Add((connectionId, groupName));
            return Task.CompletedTask;
        }
        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeCallerContext(string connectionId) : HubCallerContext
    {
        public override string ConnectionId => connectionId;
        public override string? UserIdentifier => null;
        public override System.Security.Claims.ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }
}
