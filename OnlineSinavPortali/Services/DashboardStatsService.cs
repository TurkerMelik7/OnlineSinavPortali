using OnlineSinavPortali.Data;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Services;

/// <summary>Dashboard sayaçlarının güncel değerleri (aynı zamanda SignalR "StatsChanged" yüküdür).</summary>
public record DashboardStats(int StudentCount, int AttemptCount, int InProgressStudentCount, double AveragePercentage);

public interface IDashboardStatsService
{
    Task<DashboardStats> GetAsync();
}

public class DashboardStatsService : IDashboardStatsService
{
    private readonly IUserRepository _users;
    private readonly IExamAttemptRepository _attempts;
    private readonly TimeProvider _time;

    public DashboardStatsService(IUserRepository users, IExamAttemptRepository attempts, TimeProvider time)
    {
        _users = users;
        _attempts = attempts;
        _time = time;
    }

    // DbContext tek istekte eşzamanlı sorguyu desteklemez; sırayla çalıştırılır.
    public async Task<DashboardStats> GetAsync() => new(
        await _users.CountInRoleAsync(AppRoles.Ogrenci),
        await _attempts.CountAsync(),
        await _attempts.CountStudentsInProgressAsync(_time.GetUtcNow().UtcDateTime),
        await _attempts.GetOverallAveragePercentageAsync());
}
