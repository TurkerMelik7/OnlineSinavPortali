using OnlineSinavPortali.Hubs;

namespace OnlineSinavPortali.Services;

/// <summary>
/// Aynı deneme için cevap ilerlemesi bildirimlerini kısıtlar: ilk bildirim hemen gider, aralık içindeki
/// yenileri birleştirilir ve aralık dolunca SON değer tek mesaj olarak gönderilir (öğrenci cevaplamayı
/// bıraksa bile yönetici güncel değeri görür). Tekil (singleton) olarak kaydedilir.
/// </summary>
public sealed class AnswerProgressThrottle
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(3);

    private sealed class State
    {
        public DateTime LastSent = DateTime.MinValue;
        public AnswerProgressEvent? Pending;
        public ITimer? Timer;
    }

    private readonly object _lock = new();
    private readonly Dictionary<int, State> _states = new();
    private readonly TimeProvider _time;
    private readonly ILogger<AnswerProgressThrottle> _logger;
    private readonly TimeSpan _interval;

    public AnswerProgressThrottle(TimeProvider time, ILogger<AnswerProgressThrottle> logger, TimeSpan? interval = null)
    {
        _time = time;
        _logger = logger;
        _interval = interval ?? DefaultInterval;
    }

    /// <summary>
    /// Hemen gönderilecekse gönderir; değilse son değeri saklayıp aralık sonunda gönderilmek üzere zamanlar.
    /// <paramref name="send"/> kapsamlı (scoped) nesneleri yakalamamalıdır: zamanlayıcı istek bittikten sonra çalışır.
    /// </summary>
    public Task PostAsync(AnswerProgressEvent e, Func<AnswerProgressEvent, Task> send)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        lock (_lock)
        {
            Purge(now);
            if (!_states.TryGetValue(e.AttemptId, out var state))
                _states[e.AttemptId] = state = new State();

            var elapsed = now - state.LastSent;
            if (elapsed < _interval)
            {
                state.Pending = e;
                state.Timer ??= _time.CreateTimer(_ => _ = FlushAsync(e.AttemptId, send), null, _interval - elapsed, Timeout.InfiniteTimeSpan);
                return Task.CompletedTask;
            }

            state.LastSent = now;
            state.Pending = null;
            state.Timer?.Dispose();
            state.Timer = null;
        }
        return send(e);
    }

    /// <summary>Deneme teslim edilince bekleyen bildirimi iptal eder (teslim olayı zaten son durumu taşır).</summary>
    public void Forget(int attemptId)
    {
        lock (_lock)
        {
            if (_states.Remove(attemptId, out var state))
                state.Timer?.Dispose();
        }
    }

    private async Task FlushAsync(int attemptId, Func<AnswerProgressEvent, Task> send)
    {
        AnswerProgressEvent? pending;
        lock (_lock)
        {
            if (!_states.TryGetValue(attemptId, out var state)) return;
            pending = state.Pending;
            state.Pending = null;
            state.Timer?.Dispose();
            state.Timer = null;
            if (pending is null) return;
            state.LastSent = _time.GetUtcNow().UtcDateTime;
        }

        try { await send(pending); }
        catch (Exception ex) { _logger.LogError(ex, "Cevap ilerlemesi bildirilemedi."); }
    }

    // Uzun süredir sessiz denemelerin kayıtlarını temizler (bellek sızıntısı olmasın).
    private void Purge(DateTime now)
    {
        var stale = _states.Where(kv => kv.Value.Pending is null && now - kv.Value.LastSent > TimeSpan.FromHours(1)).Select(kv => kv.Key).ToList();
        foreach (var id in stale) _states.Remove(id);
    }
}
