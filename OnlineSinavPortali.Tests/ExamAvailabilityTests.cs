using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Mappings;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Models.Public;

namespace OnlineSinavPortali.Tests;

public class ExamAvailabilityTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Tarih_yoksa_her_zaman_aciktir() =>
        Assert.Equal(ExamStatus.Open, ExamAvailability.GetStatus(null, null, Now));

    [Fact]
    public void Baslangic_gelecekteyse_yakindadir() =>
        Assert.Equal(ExamStatus.Upcoming, ExamAvailability.GetStatus(Now.AddMinutes(1), null, Now));

    [Fact]
    public void Bitis_gectiyse_suresi_dolmustur() =>
        Assert.Equal(ExamStatus.Closed, ExamAvailability.GetStatus(null, Now.AddMinutes(-1), Now));

    [Fact]
    public void Aralik_icindeyse_aciktir() =>
        Assert.Equal(ExamStatus.Open, ExamAvailability.GetStatus(Now.AddHours(-1), Now.AddHours(1), Now));

    [Fact]
    public void Sinirlar_baslangic_dahil_bitis_haric()
    {
        Assert.Equal(ExamStatus.Open, ExamAvailability.GetStatus(Now, null, Now));
        Assert.Equal(ExamStatus.Closed, ExamAvailability.GetStatus(null, Now, Now));
    }

    [Fact]
    public void Sinav_karti_toplam_puani_ve_turkiye_saatini_hesaplar()
    {
        var mapper = new MapperConfiguration(c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var exam = new Exam
        {
            Id = 1, Title = "T", Category = new Category { Name = "K" },
            StartDate = new DateTime(2099, 1, 1, 7, 0, 0, DateTimeKind.Utc),
            Questions = { new Question { Points = 10 }, new Question { Points = 25 } }
        };

        var card = mapper.Map<ExamCardViewModel>(exam);

        Assert.Equal("K", card.CategoryName);
        Assert.Equal(2, card.QuestionCount);
        Assert.Equal(35, card.TotalPoints);
        Assert.Equal(new DateTime(2099, 1, 1, 10, 0, 0), card.StartDate);
        Assert.Equal(ExamStatus.Upcoming, card.Status);
    }

    [Fact]
    public void Kayit_viewmodeli_kullanici_alanlarini_entitye_tasir_parolayi_tasimaz()
    {
        var mapper = new MapperConfiguration(c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();

        var user = mapper.Map<AppUser>(new RegisterViewModel
        {
            FullName = "Ayşe Yılmaz", UserName = "ayse", Email = "a@b.com", Password = "Gizli123", ConfirmPassword = "Gizli123", AcceptTerms = true
        });

        Assert.Equal("Ayşe Yılmaz", user.FullName);
        Assert.Equal("ayse", user.UserName);
        Assert.Equal("a@b.com", user.Email);
        Assert.Null(user.PasswordHash);
    }
}
