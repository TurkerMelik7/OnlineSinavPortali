using Microsoft.AspNetCore.SignalR;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Hubs;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Services;

/// <summary>
/// Olayları yönetici hub'ına ("Admins" grubu) yayınlar. Her yöntem hatayı yutar ve günlüğe yazar:
/// SignalR sorunu öğrencinin kayıt/sınav akışını asla bozmaz.
/// </summary>
public class SignalRExamEventNotifier : IExamEventNotifier
{
    private readonly IHubContext<AdminHub> _hub;
    private readonly IDashboardStatsService _stats;
    private readonly AnswerProgressThrottle _throttle;
    private readonly TimeProvider _time;
    private readonly ILogger<SignalRExamEventNotifier> _logger;

    public SignalRExamEventNotifier(IHubContext<AdminHub> hub, IDashboardStatsService stats,
        AnswerProgressThrottle throttle, TimeProvider time, ILogger<SignalRExamEventNotifier> logger)
    {
        _hub = hub;
        _stats = stats;
        _throttle = throttle;
        _time = time;
        _logger = logger;
    }

    public Task StudentRegisteredAsync(AppUser user) => SafeAsync(nameof(StudentRegisteredAsync), async () =>
    {
        await SendAsync(_hub, AdminEventNames.StudentRegistered, new StudentRegisteredEvent(
            user.Id, user.FullName, user.UserName ?? string.Empty, TimeHelper.ToTurkeyTime(user.CreatedAt)));
        await SendStatsAsync();
    });

    public Task ExamStartedAsync(ExamAttempt attempt, int totalQuestions) => SafeAsync(nameof(ExamStartedAsync), async () =>
    {
        var remaining = Math.Max(0, (int)Math.Ceiling((attempt.Deadline - _time.GetUtcNow().UtcDateTime).TotalSeconds));
        await SendAsync(_hub, AdminEventNames.ExamStarted, new ExamStartedEvent(
            attempt.Id, attempt.UserId, attempt.User?.FullName ?? string.Empty, attempt.User?.UserName ?? string.Empty,
            attempt.ExamId, attempt.Exam?.Title ?? string.Empty,
            TimeHelper.ToTurkeyTime(attempt.StartedAt), TimeHelper.ToTurkeyTime(attempt.Deadline),
            remaining, totalQuestions, Answered: 0));
        await SendStatsAsync();
    });

    public Task AnswerProgressAsync(int attemptId, int answered, int total) => SafeAsync(nameof(AnswerProgressAsync), () =>
    {
        // Kısıtlayıcı zamanlayıcı istek bittikten sonra da çalışabilir: yalnızca tekil hub bağlamını yakalar.
        var hub = _hub;
        return _throttle.PostAsync(new AnswerProgressEvent(attemptId, answered, total),
            e => SendAsync(hub, AdminEventNames.AnswerProgress, e));
    });

    public Task ExamSubmittedAsync(ExamAttempt attempt) => SafeAsync(nameof(ExamSubmittedAsync), async () =>
    {
        _throttle.Forget(attempt.Id);

        var percentage = attempt.TotalPoints == 0 ? 0 : Math.Round(attempt.Score * 100d / attempt.TotalPoints, 1);
        await SendAsync(_hub, AdminEventNames.ExamSubmitted, new ExamSubmittedEvent(
            attempt.Id, attempt.UserId, attempt.User?.FullName ?? string.Empty, attempt.User?.UserName ?? string.Empty,
            attempt.ExamId, attempt.Exam?.Title ?? string.Empty, attempt.Exam?.Category?.Name,
            attempt.Score, attempt.TotalPoints, percentage, attempt.IsPassed, attempt.IsAutoSubmitted,
            TimeHelper.ToTurkeyTime(attempt.StartedAt), TimeHelper.ToTurkeyTime(attempt.SubmittedAt ?? attempt.Deadline)));
        await SendStatsAsync();
    });

    private async Task SendStatsAsync() =>
        await SendAsync(_hub, AdminEventNames.StatsChanged, await _stats.GetAsync());

    private static Task SendAsync(IHubContext<AdminHub> hub, string eventName, object payload) =>
        hub.Clients.Group(AdminHub.AdminsGroup).SendAsync(eventName, payload);

    private async Task SafeAsync(string operation, Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { _logger.LogError(ex, "Yönetici paneli bildirimi gönderilemedi ({Operation}).", operation); }
    }
}
