using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Tests;

public class ExamScoringServiceTests
{
    private readonly ExamScoringService _service = new();

    // Soru Id'si i, doğru seçenek Id'si i*10 olacak şekilde sorular üretir.
    private static List<ScoringQuestion> Questions(params int[] points) =>
        points.Select((p, i) => new ScoringQuestion(i + 1, p, (i + 1) * 10)).ToList();

    private static Dictionary<int, int?> Answers(params (int Question, int? Option)[] items) =>
        items.ToDictionary(x => x.Question, x => x.Option);

    [Fact]
    public void Hepsi_dogru_tam_puan_alir_ve_gecer()
    {
        var result = _service.Score(Questions(10, 10, 10, 10),
            Answers((1, 10), (2, 20), (3, 30), (4, 40)), passingScore: 50);

        Assert.Equal(4, result.CorrectCount);
        Assert.Equal(0, result.WrongCount);
        Assert.Equal(0, result.EmptyCount);
        Assert.Equal(40, result.Score);
        Assert.Equal(40, result.TotalPoints);
        Assert.Equal(100d, result.Percentage);
        Assert.True(result.IsPassed);
    }

    [Fact]
    public void Hepsi_bos_sifir_puan_alir_ve_kalir()
    {
        var result = _service.Score(Questions(10, 10, 10),
            Answers((1, null), (2, null)), passingScore: 50); // 3. soru listede hiç yok

        Assert.Equal(0, result.CorrectCount);
        Assert.Equal(0, result.WrongCount);
        Assert.Equal(3, result.EmptyCount);
        Assert.Equal(0, result.Score);
        Assert.Equal(30, result.TotalPoints);
        Assert.Equal(0d, result.Percentage);
        Assert.False(result.IsPassed);
    }

    [Fact]
    public void Karisik_cevaplar_dogru_yanlis_bos_sayilir()
    {
        var result = _service.Score(Questions(5, 5, 5, 5),
            Answers((1, 10), (2, 99), (3, null)), passingScore: 50); // 4. soru boş

        Assert.Equal(1, result.CorrectCount);
        Assert.Equal(1, result.WrongCount);
        Assert.Equal(2, result.EmptyCount);
        Assert.Equal(5, result.Score);
        Assert.Equal(20, result.TotalPoints);
        Assert.Equal(25d, result.Percentage);
        Assert.False(result.IsPassed);
    }

    [Fact]
    public void Farkli_puanli_sorularda_puan_soru_puanina_gore_toplanir()
    {
        // 1. soru (50 puan) yanlış, 2. (30) doğru, 3. (20) doğru → 50/100
        var result = _service.Score(Questions(50, 30, 20),
            Answers((1, 99), (2, 20), (3, 30)), passingScore: 60);

        Assert.Equal(2, result.CorrectCount);
        Assert.Equal(1, result.WrongCount);
        Assert.Equal(50, result.Score);
        Assert.Equal(100, result.TotalPoints);
        Assert.Equal(50d, result.Percentage);
        Assert.False(result.IsPassed);
    }

    [Fact]
    public void Gecme_sinirinda_tam_yuzde_elli_gecer()
    {
        var result = _service.Score(Questions(10, 10),
            Answers((1, 10), (2, 99)), passingScore: 50);

        Assert.Equal(50d, result.Percentage);
        Assert.True(result.IsPassed);
    }

    [Fact]
    public void Gecme_sinirinin_hemen_altinda_kalir()
    {
        // 49/100 = %49, sınır %50
        var result = _service.Score(Questions(49, 51),
            Answers((1, 10), (2, 99)), passingScore: 50);

        Assert.Equal(49, result.Score);
        Assert.False(result.IsPassed);
    }

    [Fact]
    public void Gecme_siniri_yuvarlamaya_takilmaz()
    {
        // 1/3 = %33,33…; sınır %34 ise kalır, %33 ise geçer.
        var q = Questions(1, 1, 1);
        var a = Answers((1, 10));

        Assert.False(_service.Score(q, a, passingScore: 34).IsPassed);
        Assert.True(_service.Score(q, a, passingScore: 33).IsPassed);
    }

    [Fact]
    public void Sorusu_olmayan_sinav_sifir_puan_alir_ve_gecmis_sayilmaz()
    {
        var result = _service.Score(Array.Empty<ScoringQuestion>(), Answers(), passingScore: 0);

        Assert.Equal(0, result.CorrectCount);
        Assert.Equal(0, result.WrongCount);
        Assert.Equal(0, result.EmptyCount);
        Assert.Equal(0, result.Score);
        Assert.Equal(0, result.TotalPoints);
        Assert.Equal(0d, result.Percentage);
        Assert.False(result.IsPassed);
    }

    [Fact]
    public void Dogru_secenegi_olmayan_soruda_secilen_cevap_yanlis_sayilir()
    {
        var questions = new List<ScoringQuestion> { new(1, 10, null) };

        var result = _service.Score(questions, Answers((1, 10)), passingScore: 50);

        Assert.Equal(1, result.WrongCount);
        Assert.Equal(0, result.Score);
    }
}
