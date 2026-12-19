using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Helpers;

/// <summary>Bir denemede öğrenciye gösterilen soru ve (sırası belirlenmiş) seçenekleri.</summary>
public record LaidOutQuestion(Question Question, IReadOnlyList<Option> Options);

/// <summary>
/// Denemeye özgü soru/şık sırası.
/// - Soru sırası: karıştırma açıksa başlarken <see cref="ExamAttempt.QuestionOrder"/>'a kaydedilir; yoksa Order sırası.
/// - Şık sırası: karıştırma açıksa deneme Id'si + soru Id'siyle tohumlanır; her yenilemede aynıdır.
/// </summary>
public static class AttemptLayout
{
    public static IReadOnlyList<LaidOutQuestion> Build(Exam exam, ExamAttempt attempt)
    {
        return OrderQuestions(exam.Questions, attempt.QuestionOrder)
            .Select(q =>
            {
                var options = q.Options.OrderBy(o => o.Id).ToList();
                if (exam.ShuffleOptions)
                    ShuffleSeeded(options, SeedFor(attempt.Id, q.Id));
                return new LaidOutQuestion(q, options);
            })
            .ToList();
    }

    /// <summary>Kayıtlı sıra (virgülle ayrılmış Id'ler) varsa ona göre, yoksa Order sırasına göre dizer. Listede olmayan sorular sona eklenir.</summary>
    public static List<Question> OrderQuestions(IEnumerable<Question> questions, string? questionOrder)
    {
        var byOrder = questions.OrderBy(q => q.Order).ThenBy(q => q.Id).ToList();
        if (string.IsNullOrWhiteSpace(questionOrder)) return byOrder;

        var lookup = byOrder.ToDictionary(q => q.Id);
        var result = new List<Question>(byOrder.Count);
        foreach (var part in questionOrder.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out var id) && lookup.Remove(id, out var question))
                result.Add(question);
        }
        result.AddRange(byOrder.Where(q => lookup.ContainsKey(q.Id)));
        return result;
    }

    /// <summary>Denemeyi başlatırken soru sırasını rastgele karıştırıp saklanacak biçime çevirir.</summary>
    public static string ShuffleQuestionIds(IEnumerable<Question> questions, Random random)
    {
        var ids = questions.OrderBy(q => q.Order).ThenBy(q => q.Id).Select(q => q.Id).ToList();
        for (var i = ids.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (ids[i], ids[j]) = (ids[j], ids[i]);
        }
        return string.Join(',', ids);
    }

    public static uint SeedFor(int attemptId, int questionId) =>
        unchecked((uint)attemptId * 2654435761u ^ (uint)questionId * 40503u);

    /// <summary>
    /// Tohumlu Fisher–Yates. Kendi küçük üreteci (SplitMix32) kullanılır; böylece sıra .NET sürümüne bağlı değişmez.
    /// </summary>
    public static void ShuffleSeeded<T>(IList<T> items, uint seed)
    {
        var state = seed;
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = (int)(NextUInt(ref state) % (uint)(i + 1));
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private static uint NextUInt(ref uint state)
    {
        state = unchecked(state + 0x9E3779B9u);
        var z = state;
        z = unchecked((z ^ (z >> 16)) * 0x85EBCA6Bu);
        z = unchecked((z ^ (z >> 13)) * 0xC2B2AE35u);
        return z ^ (z >> 16);
    }
}
