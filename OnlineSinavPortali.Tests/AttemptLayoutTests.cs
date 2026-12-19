using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Mappings;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Models.Public;

namespace OnlineSinavPortali.Tests;

public class AttemptLayoutTests
{
    private static Exam NewExam(bool shuffleOptions = false)
    {
        var exam = new Exam { Id = 1, Title = "S", ShuffleOptions = shuffleOptions };
        for (var i = 1; i <= 3; i++)
        {
            var q = new Question { Id = i, Order = i, Text = $"Soru {i}", Points = 10, ExamId = 1 };
            for (var k = 0; k < 5; k++)
                q.Options.Add(new Option { Id = i * 10 + k, Text = $"S{k}", IsCorrect = k == 0, QuestionId = i });
            exam.Questions.Add(q);
        }
        return exam;
    }

    [Fact]
    public void Kayitli_soru_sirasi_uygulanir_listede_olmayanlar_sona_eklenir()
    {
        var exam = NewExam();

        var ordered = AttemptLayout.OrderQuestions(exam.Questions, "3,1");

        Assert.Equal(new[] { 3, 1, 2 }, ordered.Select(q => q.Id));
    }

    [Fact]
    public void Sira_yoksa_Order_sirasi_kullanilir() =>
        Assert.Equal(new[] { 1, 2, 3 }, AttemptLayout.OrderQuestions(NewExam().Questions, null).Select(q => q.Id));

    [Fact]
    public void Sik_karistirma_ayni_deneme_icin_sabit_farkli_deneme_icin_degisebilir()
    {
        var exam = NewExam(shuffleOptions: true);
        var attempt = new ExamAttempt { Id = 7 };

        var a = AttemptLayout.Build(exam, attempt).Select(l => string.Join(",", l.Options.Select(o => o.Id))).ToList();
        var b = AttemptLayout.Build(exam, attempt).Select(l => string.Join(",", l.Options.Select(o => o.Id))).ToList();
        Assert.Equal(a, b); // yenileme sırayı değiştirmez

        // Tüm seçenekler korunur
        Assert.All(AttemptLayout.Build(exam, attempt), l => Assert.Equal(5, l.Options.Select(o => o.Id).Distinct().Count()));

        // Çok sayıda farklı denemede en az bir sıra farklı olmalı (karıştırma gerçekten çalışıyor)
        var distinct = Enumerable.Range(1, 30)
            .Select(id => string.Join(",", AttemptLayout.Build(exam, new ExamAttempt { Id = id })[0].Options.Select(o => o.Id)))
            .Distinct().Count();
        Assert.True(distinct > 1);
    }

    [Fact]
    public void Karistirma_kapaliysa_sikler_Id_sirasindadir()
    {
        var layout = AttemptLayout.Build(NewExam(shuffleOptions: false), new ExamAttempt { Id = 3 });

        Assert.Equal(new[] { 10, 11, 12, 13, 14 }, layout[0].Options.Select(o => o.Id));
    }

    [Fact]
    public void Cozme_modeli_dogru_cevap_bilgisi_tasimaz()
    {
        // IsCorrect (veya benzeri) hiçbir çözme modelinde bulunmamalı: sayfaya/JSON'a sızmaz.
        foreach (var type in new[] { typeof(SolveOptionViewModel), typeof(SolveQuestionViewModel), typeof(ExamSolveViewModel) })
            Assert.DoesNotContain(type.GetProperties(), p => p.Name.Contains("Correct", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Cozme_modeli_sik_harflerini_ve_secili_cevabi_haritalar()
    {
        var mapper = new MapperConfiguration(c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var exam = NewExam();
        var attempt = new ExamAttempt
        {
            Id = 5, Exam = exam, ExamId = 1, Deadline = DateTime.UtcNow.AddMinutes(10),
            Answers = { new AttemptAnswer { QuestionId = 2, SelectedOptionId = 21 } }
        };

        var vm = mapper.Map<ExamSolveViewModel>(attempt);

        Assert.Equal(3, vm.TotalQuestions);
        Assert.Equal(1, vm.AnsweredCount);
        Assert.InRange(vm.RemainingSeconds, 590, 600);
        Assert.Equal(new[] { "A", "B", "C", "D", "E" }, vm.Questions[0].Options.Select(o => o.Letter));
        Assert.Equal(21, vm.Questions[1].SelectedOptionId);
        Assert.Equal(new[] { 1, 2, 3 }, vm.Questions.Select(q => q.Number));
    }

    [Fact]
    public void Sonuc_modeli_dogru_yanlis_bos_durumlarini_belirler()
    {
        var mapper = new MapperConfiguration(c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var attempt = new ExamAttempt
        {
            Id = 5, Exam = NewExam(), ExamId = 1,
            StartedAt = new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc),
            SubmittedAt = new DateTime(2026, 12, 20, 9, 12, 0, DateTimeKind.Utc),
            Deadline = new DateTime(2026, 12, 20, 9, 30, 0, DateTimeKind.Utc),
            Answers =
            {
                new AttemptAnswer { QuestionId = 1, SelectedOptionId = 10 }, // doğru
                new AttemptAnswer { QuestionId = 2, SelectedOptionId = 21 }  // yanlış
            }
        };

        var vm = mapper.Map<ExamResultViewModel>(attempt);

        Assert.Equal(new[] { AnswerState.Correct, AnswerState.Wrong, AnswerState.Empty }, vm.Questions.Select(q => q.State));
        Assert.Equal(TimeSpan.FromMinutes(12), vm.Duration);
        Assert.Equal(new DateTime(2026, 12, 20, 12, 0, 0), vm.StartedAt); // Türkiye saati
        Assert.Contains(vm.Questions[1].Options, o => o.IsSelected && !o.IsCorrect);
    }
}
