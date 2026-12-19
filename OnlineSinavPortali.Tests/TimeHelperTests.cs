using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Mappings;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Tests;

public class TimeHelperTests
{
    [Fact]
    public void Utc_Turkiye_saatine_uc_saat_ekler()
    {
        var utc = new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 6, 1, 12, 0, 0), TimeHelper.ToTurkeyTime(utc));
    }

    [Fact]
    public void Turkiye_saati_utcye_cevrilir_ve_kind_utc_olur()
    {
        var local = new DateTime(2026, 12, 20, 10, 30, 0, DateTimeKind.Unspecified);
        var utc = TimeHelper.ToUtc(local);

        Assert.Equal(new DateTime(2026, 12, 20, 7, 30, 0), utc);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
    }

    [Fact]
    public void Kind_belirtilmemis_veritabani_degeri_utc_kabul_edilir()
    {
        var fromDb = new DateTime(2026, 12, 20, 7, 30, 0, DateTimeKind.Unspecified);
        Assert.Equal(new DateTime(2026, 12, 20, 10, 30, 0), TimeHelper.ToTurkeyTime(fromDb));
    }

    [Fact]
    public void Gidis_donus_ayni_degeri_verir_ve_null_korunur()
    {
        var local = new DateTime(2026, 3, 29, 2, 15, 0);
        Assert.Equal(local, TimeHelper.ToTurkeyTime(TimeHelper.ToUtc(local)));
        Assert.Null(TimeHelper.ToUtc((DateTime?)null));
        Assert.Null(TimeHelper.ToTurkeyTime((DateTime?)null));
    }

    [Fact]
    public void Sinav_tarihleri_formda_turkiye_saati_veritabaninda_utc_olur()
    {
        var mapper = new MapperConfiguration(c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();

        var exam = mapper.Map<Exam>(new ExamViewModel
        {
            Title = "T", CategoryId = 1,
            StartDate = new DateTime(2026, 12, 20, 10, 0, 0),
            EndDate = new DateTime(2026, 12, 20, 12, 0, 0)
        });
        Assert.Equal(new DateTime(2026, 12, 20, 7, 0, 0), exam.StartDate);
        Assert.Equal(DateTimeKind.Utc, exam.StartDate!.Value.Kind);
        Assert.Equal(new DateTime(2026, 12, 20, 9, 0, 0), exam.EndDate);

        exam.CreatedAt = new DateTime(2026, 12, 20, 6, 0, 0, DateTimeKind.Utc);
        var vm = mapper.Map<ExamViewModel>(exam);
        Assert.Equal(new DateTime(2026, 12, 20, 10, 0, 0), vm.StartDate);
        Assert.Equal(new DateTime(2026, 12, 20, 9, 0, 0), vm.CreatedAt);
    }
}
