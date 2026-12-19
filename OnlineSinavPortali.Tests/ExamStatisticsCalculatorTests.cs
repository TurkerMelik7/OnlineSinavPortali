using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Tests;

public class ExamStatisticsCalculatorTests
{
    // 3 soru; doğru seçenek Id'leri: soru 1 → 11, soru 2 → 21, soru 3 → 31
    private static readonly List<StatQuestion> Questions = new()
    {
        new(1, 1, "S1", 10, 11),
        new(2, 2, "S2", 10, 21),
        new(3, 3, "S3", 20, 31)
    };

    private static StatAttempt Attempt(int score, int total, bool passed, int? a1, int? a2, int? a3) =>
        new(score, total, passed, new Dictionary<int, int?> { [1] = a1, [2] = a2, [3] = a3 });

    [Fact]
    public void Teslim_yoksa_her_deger_sifirdir()
    {
        var stats = ExamStatisticsCalculator.Calculate(Questions, Array.Empty<StatAttempt>());

        Assert.Equal(0, stats.ParticipantCount);
        Assert.Equal(0, stats.AveragePercentage);
        Assert.Equal(0, stats.PassRate);
        Assert.All(stats.Distribution, b => Assert.Equal(0, b.Count));
        Assert.All(stats.Questions, q => Assert.Equal(0, q.Total));
        Assert.DoesNotContain(stats.Questions, q => q.IsHardest);
    }

    [Fact]
    public void Ortalama_en_yuksek_en_dusuk_ve_gecme_orani_hesaplanir()
    {
        var attempts = new[]
        {
            Attempt(40, 40, true, 11, 21, 31),   // %100
            Attempt(20, 40, true, 11, 21, null), // %50
            Attempt(0, 40, false, 12, 22, 32)    // %0
        };

        var stats = ExamStatisticsCalculator.Calculate(Questions, attempts);

        Assert.Equal(3, stats.ParticipantCount);
        Assert.Equal(50, stats.AveragePercentage);
        Assert.Equal(100, stats.HighestPercentage);
        Assert.Equal(0, stats.LowestPercentage);
        Assert.Equal(66.7, stats.PassRate);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(20, 0)]
    [InlineData(20.5, 1)]
    [InlineData(40, 1)]
    [InlineData(41, 2)]
    [InlineData(60, 2)]
    [InlineData(80, 3)]
    [InlineData(80.1, 4)]
    [InlineData(100, 4)]
    public void Puan_dagilimi_araliklari_ust_sinir_dahil_dogru_kovaya_koyar(double percentage, int bucket) =>
        Assert.Equal(bucket, ExamStatisticsCalculator.BucketIndex(percentage));

    [Fact]
    public void Dagilim_bes_aralik_ve_yuzdeleri_icerir()
    {
        var attempts = new[]
        {
            Attempt(0, 40, false, null, null, null),
            Attempt(40, 40, true, 11, 21, 31),
            Attempt(40, 40, true, 11, 21, 31),
            Attempt(38, 40, true, 11, 21, 31)
        };

        var stats = ExamStatisticsCalculator.Calculate(Questions, attempts);

        Assert.Equal(new[] { "0–20", "21–40", "41–60", "61–80", "81–100" }, stats.Distribution.Select(b => b.Label));
        Assert.Equal(new[] { 1, 0, 0, 0, 3 }, stats.Distribution.Select(b => b.Count));
        Assert.Equal(75, stats.Distribution[4].Percent);
    }

    [Fact]
    public void Soru_analizi_dogru_yanlis_ve_bos_sayar_ve_toplam_yuzde_yuzdur()
    {
        var attempts = new[]
        {
            Attempt(10, 40, false, 11, 22, null), // S1 doğru, S2 yanlış, S3 boş
            Attempt(10, 40, false, 12, 21, null), // S1 yanlış, S2 doğru, S3 boş
            Attempt(40, 40, true, 11, 21, 31),
            Attempt(20, 40, true, 11, 22, 31)
        };

        var stats = ExamStatisticsCalculator.Calculate(Questions, attempts);
        var s1 = stats.Questions[0];
        var s3 = stats.Questions[2];

        Assert.Equal((3, 1, 0), (s1.Correct, s1.Wrong, s1.Empty));
        Assert.Equal(75, s1.CorrectPercent);
        Assert.Equal((2, 0, 2), (s3.Correct, s3.Wrong, s3.Empty));
        Assert.All(stats.Questions, q => Assert.Equal(100, q.CorrectPercent + q.WrongPercent + q.EmptyPercent));
    }

    [Fact]
    public void En_cok_yanlis_yapilan_sorular_vurgulanir_ve_hic_yanlis_olmayan_vurgulanmaz()
    {
        var questions = new List<StatQuestion>
        {
            new(1, 1, "A", 1, 11), new(2, 2, "B", 1, 21), new(3, 3, "C", 1, 31), new(4, 4, "D", 1, 41), new(5, 5, "E", 1, 51)
        };
        Dictionary<int, int?> Answers(params (int q, int? o)[] pairs) => pairs.ToDictionary(p => p.q, p => p.o);
        var attempts = new[]
        {
            new StatAttempt(0, 5, false, Answers((1, 12), (2, 22), (3, 32), (4, 41), (5, 51))),
            new StatAttempt(0, 5, false, Answers((1, 12), (2, 22), (3, 31), (4, 41), (5, 51))),
            new StatAttempt(0, 5, false, Answers((1, 12), (2, 21), (3, 31), (4, 41), (5, 51)))
        };

        var stats = ExamStatisticsCalculator.Calculate(questions, attempts);

        // Yanlışlar: A=3, B=2, C=1, D=0, E=0 → ilk üçü vurgulanır, hiç yanlış olmayanlar vurgulanmaz.
        Assert.Equal(new[] { 1, 2, 3 }, stats.Questions.Where(q => q.IsHardest).Select(q => q.Question.QuestionId));
    }

    [Fact]
    public void Dogru_cevabi_olmayan_soruda_secilen_her_sey_yanlis_sayilir()
    {
        var questions = new List<StatQuestion> { new(1, 1, "A", 1, null) };
        var attempts = new[] { new StatAttempt(0, 1, false, new Dictionary<int, int?> { [1] = 5 }) };

        var stat = ExamStatisticsCalculator.Calculate(questions, attempts).Questions[0];

        Assert.Equal((0, 1, 0), (stat.Correct, stat.Wrong, stat.Empty));
    }
}

public class CsvWriterTests
{
    [Fact]
    public void Cikti_utf8_bom_ile_baslar_ve_ayirac_noktali_virguldur()
    {
        var bytes = CsvWriter.Build(new[] { "Ad", "Puan" }, new[] { new string?[] { "Çağrı Şen", "85,5" } });

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3));
        var text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.Equal("Ad;Puan\r\nÇağrı Şen;85,5\r\n", text);
    }

    [Theory]
    [InlineData("a;b", "\"a;b\"")]
    [InlineData("a\"b", "\"a\"\"b\"")]
    [InlineData("a\nb", "\"a\nb\"")]
    [InlineData(null, "")]
    [InlineData("düz", "düz")]
    public void Ozel_karakterler_tirnaklanir(string? input, string expected) =>
        Assert.Equal(expected, CsvWriter.Escape(input));

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+90555", "'+90555")]
    [InlineData("-5", "'-5")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    public void Formul_enjeksiyonuna_karsi_baslarina_kesme_eklenir(string input, string expected) =>
        Assert.Equal(expected, CsvWriter.Escape(input));
}
