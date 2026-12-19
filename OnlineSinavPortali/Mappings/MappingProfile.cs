using AutoMapper;
using OnlineSinavPortali.Areas.Admin.Models;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Models.Public;
using OnlineSinavPortali.Repositories;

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
            // deneme sayısı ve istatistikler denetleyicide doldurulur
            .ForMember(d => d.AttemptCount, o => o.Ignore())
            .ForMember(d => d.SubmittedCount, o => o.Ignore())
            .ForMember(d => d.AveragePercentage, o => o.Ignore())
            .ForMember(d => d.PassRate, o => o.Ignore());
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
            .ForMember(d => d.Action, o => o.Ignore()) // butonun durumu denetleyicide belirlenir
            .ForMember(d => d.AttemptId, o => o.Ignore())
            .ForMember(d => d.AttemptSubmitted, o => o.Ignore());

        MapExamTaking();
        MapAdminManagement();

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

    // Sınava girme akışı: çözme sayfası, sonuç ve Sınavlarım. Soru/şık sırası denemeye özgüdür (AttemptLayout).
    private void MapExamTaking()
    {
        // Çözme sayfası: IsCorrect bilgisi hiçbir hedef modelde yoktur.
        CreateMap<Option, SolveOptionViewModel>()
            .ForMember(d => d.OptionId, o => o.MapFrom(s => s.Id))
            .ForMember(d => d.Letter, o => o.Ignore());
        CreateMap<Question, SolveQuestionViewModel>()
            .ForMember(d => d.QuestionId, o => o.MapFrom(s => s.Id))
            .ForMember(d => d.Number, o => o.Ignore())
            .ForMember(d => d.SelectedOptionId, o => o.Ignore())
            .ForMember(d => d.Options, o => o.Ignore());
        CreateMap<ExamAttempt, ExamSolveViewModel>()
            .ForMember(d => d.AttemptId, o => o.MapFrom(s => s.Id))
            .ForMember(d => d.ExamTitle, o => o.MapFrom(s => s.Exam!.Title))
            .ForMember(d => d.RemainingSeconds, o => o.MapFrom(s => RemainingSeconds(s.Deadline)))
            .ForMember(d => d.TotalQuestions, o => o.MapFrom(s => s.Exam!.Questions.Count))
            .ForMember(d => d.AnsweredCount, o => o.Ignore())
            .ForMember(d => d.Questions, o => o.MapFrom((s, _, _, ctx) =>
            {
                var answers = s.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);
                return AttemptLayout.Build(s.Exam!, s).Select((lq, i) =>
                {
                    var q = ctx.Mapper.Map<SolveQuestionViewModel>(lq.Question);
                    q.Number = i + 1;
                    q.SelectedOptionId = answers.GetValueOrDefault(lq.Question.Id);
                    q.Options = ctx.Mapper.Map<List<SolveOptionViewModel>>(lq.Options);
                    for (var k = 0; k < q.Options.Count; k++) q.Options[k].Letter = Letter(k);
                    return q;
                }).ToList();
            }))
            .AfterMap((_, d) => d.AnsweredCount = d.Questions.Count(q => q.SelectedOptionId.HasValue));

        // Sonuç sayfası: öğrencinin seçimi ve doğru şık (teslimden sonra gösterilir).
        CreateMap<ExamAttempt, ExamResultViewModel>()
            .ForMember(d => d.AttemptId, o => o.MapFrom(s => s.Id))
            .ForMember(d => d.ExamTitle, o => o.MapFrom(s => s.Exam!.Title))
            .ForMember(d => d.PassingScore, o => o.MapFrom(s => s.Exam!.PassingScore))
            .ForMember(d => d.StartedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.StartedAt)))
            .ForMember(d => d.SubmittedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.SubmittedAt ?? s.Deadline)))
            .ForMember(d => d.Duration, o => o.MapFrom(s => (s.SubmittedAt ?? s.Deadline) - s.StartedAt))
            .ForMember(d => d.Questions, o => o.MapFrom(s => BuildResultQuestions(s)));

        // Sınavlarım listesi
        CreateMap<ExamAttempt, MyExamItemViewModel>()
            .ForMember(d => d.AttemptId, o => o.MapFrom(s => s.Id))
            .ForMember(d => d.ExamTitle, o => o.MapFrom(s => s.Exam!.Title))
            .ForMember(d => d.CategoryName, o => o.MapFrom(s => s.Exam!.Category != null ? s.Exam.Category.Name : null))
            .ForMember(d => d.StartedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.StartedAt)))
            .ForMember(d => d.SubmittedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.SubmittedAt)))
            .ForMember(d => d.IsSubmitted, o => o.MapFrom(s => s.SubmittedAt != null))
            .ForMember(d => d.RemainingSeconds, o => o.MapFrom(s => s.SubmittedAt != null ? 0 : RemainingSeconds(s.Deadline)));
    }

    // ---------- Yönetim paneli: kullanıcılar, sonuçlar ----------

    private void MapAdminManagement()
    {
        CreateMap<UserListRow, UserListItemViewModel>()
            .ForMember(d => d.Id, o => o.MapFrom(s => s.User.Id))
            .ForMember(d => d.FullName, o => o.MapFrom(s => s.User.FullName))
            .ForMember(d => d.UserName, o => o.MapFrom(s => s.User.UserName))
            .ForMember(d => d.Email, o => o.MapFrom(s => s.User.Email))
            .ForMember(d => d.IsActive, o => o.MapFrom(s => s.User.IsActive))
            .ForMember(d => d.CreatedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.User.CreatedAt)))
            .ForMember(d => d.IsCurrentUser, o => o.Ignore()); // oturumdaki kullanıcı denetleyicide işaretlenir

        CreateMap<AppUser, UserListItemViewModel>()
            .ForMember(d => d.Roles, o => o.Ignore())
            .ForMember(d => d.AttemptCount, o => o.Ignore())
            .ForMember(d => d.IsCurrentUser, o => o.Ignore())
            .ForMember(d => d.CreatedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.CreatedAt)));

        CreateMap<RoleRow, RoleListItemViewModel>()
            .ForMember(d => d.IsSystem, o => o.MapFrom(s => Data.AppRoles.All.Contains(s.Name)));

        CreateMap<AppUser, RecentStudentViewModel>()
            .ForMember(d => d.CreatedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.CreatedAt)));

        CreateMap<InProgressRow, LiveAttemptViewModel>()
            .ForMember(d => d.StartedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.StartedAt)))
            .ForMember(d => d.Deadline, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.Deadline)))
            .ForMember(d => d.RemainingSeconds, o => o.MapFrom(s => RemainingSeconds(s.Deadline)));

        CreateMap<ExamAttempt, AdminResultItemViewModel>()
            .ForMember(d => d.AttemptId, o => o.MapFrom(s => s.Id))
            .ForMember(d => d.StudentName, o => o.MapFrom(s => s.User!.FullName))
            .ForMember(d => d.UserName, o => o.MapFrom(s => s.User!.UserName))
            .ForMember(d => d.ExamTitle, o => o.MapFrom(s => s.Exam!.Title))
            .ForMember(d => d.CategoryName, o => o.MapFrom(s => s.Exam!.Category != null ? s.Exam.Category.Name : null))
            .ForMember(d => d.StartedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.StartedAt)))
            .ForMember(d => d.SubmittedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.SubmittedAt)))
            .ForMember(d => d.Status, o => o.MapFrom(s => AttemptStatusOf(s)));

        CreateMap<StudentResultGroup, StudentResultGroupViewModel>()
            .ForMember(d => d.StudentName, o => o.MapFrom(s => s.FullName))
            .ForMember(d => d.Items, o => o.MapFrom(s => s.Attempts));

        CreateMap<ExamAttempt, AdminAttemptDetailViewModel>()
            .ForMember(d => d.AttemptId, o => o.MapFrom(s => s.Id))
            .ForMember(d => d.StudentId, o => o.MapFrom(s => s.UserId))
            .ForMember(d => d.StudentName, o => o.MapFrom(s => s.User!.FullName))
            .ForMember(d => d.UserName, o => o.MapFrom(s => s.User!.UserName))
            .ForMember(d => d.Email, o => o.MapFrom(s => s.User!.Email))
            .ForMember(d => d.ExamTitle, o => o.MapFrom(s => s.Exam!.Title))
            .ForMember(d => d.CategoryName, o => o.MapFrom(s => s.Exam!.Category != null ? s.Exam.Category.Name : null))
            .ForMember(d => d.PassingScore, o => o.MapFrom(s => s.Exam!.PassingScore))
            .ForMember(d => d.StartedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.StartedAt)))
            .ForMember(d => d.SubmittedAt, o => o.MapFrom(s => TimeHelper.ToTurkeyTime(s.SubmittedAt)))
            .ForMember(d => d.Status, o => o.MapFrom(s => AttemptStatusOf(s)))
            .ForMember(d => d.Questions, o => o.MapFrom(s => BuildResultQuestions(s)));
    }

    private static AdminAttemptStatus AttemptStatusOf(ExamAttempt a) =>
        a.SubmittedAt is null ? AdminAttemptStatus.InProgress
        : a.IsAutoSubmitted ? AdminAttemptStatus.AutoSubmitted
        : AdminAttemptStatus.Submitted;

    private static string Letter(int index) => ((char)('A' + index)).ToString();

    // Kalan süre (saniye, yukarı yuvarlanır); sunucu saatine göre.
    private static int RemainingSeconds(DateTime deadlineUtc) =>
        Math.Max(0, (int)Math.Ceiling((deadlineUtc - DateTime.UtcNow).TotalSeconds));

    private static List<ResultQuestionViewModel> BuildResultQuestions(ExamAttempt attempt)
    {
        var answers = attempt.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);

        return AttemptLayout.Build(attempt.Exam!, attempt).Select((lq, i) =>
        {
            var selectedId = answers.GetValueOrDefault(lq.Question.Id);
            var correctId = lq.Options.FirstOrDefault(o => o.IsCorrect)?.Id;

            return new ResultQuestionViewModel
            {
                Number = i + 1,
                Text = lq.Question.Text,
                Points = lq.Question.Points,
                State = selectedId is null ? AnswerState.Empty
                    : selectedId == correctId ? AnswerState.Correct : AnswerState.Wrong,
                Options = lq.Options.Select((o, k) => new ResultOptionViewModel
                {
                    Letter = Letter(k),
                    Text = o.Text,
                    IsSelected = o.Id == selectedId,
                    IsCorrect = o.IsCorrect
                }).ToList()
            };
        }).ToList();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
