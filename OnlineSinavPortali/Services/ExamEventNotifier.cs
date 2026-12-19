using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Services;

/// <summary>
/// Sınav olaylarını (başlama, teslim) tek noktadan bildirir. Yönetici panelinde canlı bildirim
/// (SignalR) bu arayüz üzerinden bağlanacaktır. Parametre olarak verilen deneme Exam ve User bilgisiyle yüklüdür.
/// </summary>
public interface IExamEventNotifier
{
    Task ExamStartedAsync(ExamAttempt attempt);
    Task ExamSubmittedAsync(ExamAttempt attempt);
}

/// <summary>Şimdilik hiçbir şey yapmayan bildirici.</summary>
public class NullExamEventNotifier : IExamEventNotifier
{
    public Task ExamStartedAsync(ExamAttempt attempt) => Task.CompletedTask;
    public Task ExamSubmittedAsync(ExamAttempt attempt) => Task.CompletedTask;
}
