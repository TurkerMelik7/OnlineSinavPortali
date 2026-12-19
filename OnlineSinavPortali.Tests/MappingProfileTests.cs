using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using OnlineSinavPortali.Mappings;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Tests;

public class MappingProfileTests
{
    private static IMapper CreateMapper()
    {
        var config = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance);
        return config.CreateMapper();
    }

    [Fact]
    public void Yapilandirma_gecerlidir()
    {
        var config = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance);
        config.AssertConfigurationIsValid();
    }

    [Fact]
    public void Soru_viewmodele_secenekler_id_sirasiyla_ve_dogru_indeksle_donusur()
    {
        var question = new Question
        {
            Id = 1, ExamId = 2, Text = "S", Points = 5, Order = 1,
            Options =
            {
                new Option { Id = 12, Text = "C", IsCorrect = false },
                new Option { Id = 10, Text = "A", IsCorrect = false },
                new Option { Id = 11, Text = "B", IsCorrect = true }
            }
        };

        var vm = CreateMapper().Map<QuestionViewModel>(question);

        Assert.Equal(new[] { "A", "B", "C" }, vm.Options.Select(o => o.Text));
        Assert.Equal(1, vm.CorrectIndex);
    }

    [Fact]
    public void Viewmodelden_sinava_bos_aciklama_null_olur_ve_olusturma_tarihi_korunur()
    {
        var mapper = CreateMapper();
        var created = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var exam = new Exam { Id = 3, Title = "Eski", CreatedAt = created };

        mapper.Map(new ExamViewModel { Id = 3, Title = "Yeni", Description = "   ", CategoryId = 1, PassingScore = 70 }, exam);

        Assert.Equal("Yeni", exam.Title);
        Assert.Null(exam.Description);
        Assert.Equal(70, exam.PassingScore);
        Assert.Equal(created, exam.CreatedAt);
    }
}
