using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Services;

/// <summary>
/// Sistem olaylarını (öğrenci kaydı, sınav başlama, cevap ilerlemesi, teslim) tek noktadan bildirir.
/// Yönetici panelindeki canlı güncelleme (SignalR) bu arayüz üzerinden beslenir. Uygulamalar öğrenci
/// akışını asla bozmamalıdır: hata yutulur ve günlüğe yazılır. Verilen deneme User ve Exam bilgisiyle yüklüdür.
/// </summary>
public interface IExamEventNotifier
{
    Task StudentRegisteredAsync(AppUser user);
    Task ExamStartedAsync(ExamAttempt attempt, int totalQuestions);

    /// <summary>Cevaplanan / toplam soru sayısı. Uygulama sık çağrıları kısıtlayabilir.</summary>
    Task AnswerProgressAsync(int attemptId, int answered, int total);
    Task ExamSubmittedAsync(ExamAttempt attempt);
}

/// <summary>Hiçbir şey yapmayan bildirici (testler için).</summary>
public class NullExamEventNotifier : IExamEventNotifier
{
    public Task StudentRegisteredAsync(AppUser user) => Task.CompletedTask;
    public Task ExamStartedAsync(ExamAttempt attempt, int totalQuestions) => Task.CompletedTask;
    public Task AnswerProgressAsync(int attemptId, int answered, int total) => Task.CompletedTask;
    public Task ExamSubmittedAsync(ExamAttempt attempt) => Task.CompletedTask;
}
