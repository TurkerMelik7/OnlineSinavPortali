using AutoMapper;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Models.Public;

namespace OnlineSinavPortali.Mappings;

/// <summary>Entity ↔ ViewModel dönüşümleri.</summary>
public class MappingProfile : Profile
{
    public MappingProfile()
    {
        // Kategori
        CreateMap<Category, CategoryViewModel>()
            .ForMember(d => d.ExamCount, o => o.MapFrom(s => s.Exams.Count));
        CreateMap<CategoryViewModel, Category>()
            .ForMember(d => d.Description, o => o.MapFrom(s => Clean(s.Description)))
            .ForMember(d => d.Exams, o => o.Ignore());

        // Sınav
        CreateMap<Exam, ExamViewModel>()
            .ForMember(d => d.CategoryName, o => o.MapFrom(s => s.Category != null ? s.Category.Name : null))
            .ForMember(d => d.QuestionCount, o => o.MapFrom(s => s.Questions.Count))
            // Veritabanı UTC → ekran Türkiye saati (tek dönüşüm noktası)
            .ForMember(d => d.StartDate, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.StartDate)))
            .ForMember(d => d.EndDate, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.EndDate)))
            .ForMember(d => d.CreatedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.CreatedAt)))
            .ForMember(d => d.AttemptCount, o => o.Ignore()); // deneme sayısı denetleyicide doldurulur
        CreateMap<ExamViewModel, Exam>()
            .ForMember(d => d.Description, o => o.MapFrom(s => Clean(s.Description)))
            // Form Türkiye saatiyle girilir → UTC saklanır
            .ForMember(d => d.StartDate, o => o.MapFrom(s => TimeHelper.ToUtc(s.StartDate)))
            .ForMember(d => d.EndDate, o => o.MapFrom(s => TimeHelper.ToUtc(s.EndDate)))
            .ForMember(d => d.CreatedAt, o => o.Ignore())
            .ForMember(d => d.Category, o => o.Ignore())
            .ForMember(d => d.Questions, o => o.Ignore())
            .ForMember(d => d.Attempts, o => o.Ignore());

        // Genel (öğrenci) arayüzü: kartlar ve detay. Tarihler Türkiye saatine çevrilir; durum şu ana göre hesaplanır.
        CreateMap<Exam, ExamCardViewModel>()
            .ForMember(d => d.CategoryName, o => o.MapFrom(s => s.Category != null ? s.Category.Name : null))
            .ForMember(d => d.QuestionCount, o => o.MapFrom(s => s.Questions.Count))
            .ForMember(d => d.TotalPoints, o => o.MapFrom(s => s.Questions.Sum(q => q.Points)))
            .ForMember(d => d.StartDate, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.StartDate)))
            .ForMember(d => d.EndDate, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.EndDate)))
            .ForMember(d => d.Status, o => o.MapFrom(s => ExamAvailability.GetStatus(s.StartDate, s.EndDate, DateTime.UtcNow)));
        CreateMap<Exam, ExamDetailViewModel>()
            .IncludeBase<Exam, ExamCardViewModel>()
            .ForMember(d => d.Action, o => o.Ignore()); // butonun durumu denetleyicide belirlenir

        // Üyelik
        CreateMap<AppUser, ProfileViewModel>()
            .ForMember(d => d.CreatedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.CreatedAt)));
        // Parola alanları entity'ye aktarılmaz; parola UserManager ile hash'lenerek kaydedilir.
        CreateMap<RegisterViewModel, AppUser>(MemberList.Source)
            .ForSourceMember(s => s.Password, o => o.DoNotValidate())
            .ForSourceMember(s => s.ConfirmPassword, o => o.DoNotValidate())
            .ForSourceMember(s => s.AcceptTerms, o => o.DoNotValidate());

        // Soru: seçenekler Id sırasıyla, doğru cevap indeksi aynı sıraya göre hesaplanır.
        CreateMap<Option, OptionViewModel>();
        CreateMap<Question, QuestionViewModel>()
            .ForMember(d => d.Options, o => o.MapFrom(s => s.Options.OrderBy(x => x.Id)))
            .ForMember(d => d.CorrectIndex, o => o.MapFrom(s => s.Options.OrderBy(x => x.Id).ToList().FindIndex(x => x.IsCorrect)));
        // Yalnızca soru alanları; seçenekler (boş ayıklama + tek doğru cevap kuralı) denetleyicide kurulur.
        CreateMap<QuestionViewModel, Question>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.Exam, o => o.Ignore())
            .ForMember(d => d.Options, o => o.Ignore());
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
