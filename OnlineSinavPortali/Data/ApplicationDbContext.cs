using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Data;

public class ApplicationDbContext : IdentityDbContext<AppUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Option> Options => Set<Option>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(e =>
        {
            e.Property(x => x.FullName).IsRequired().HasMaxLength(100);
        });

        modelBuilder.Entity<Category>(e =>
        {
            e.Property(x => x.Name).IsRequired().HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<Exam>(e =>
        {
            e.Property(x => x.Title).IsRequired().HasMaxLength(150);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Exam_DurationMinutes", "[DurationMinutes] BETWEEN 1 AND 600");
                t.HasCheckConstraint("CK_Exam_PassingScore", "[PassingScore] BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_Exam_DateRange", "[StartDate] IS NULL OR [EndDate] IS NULL OR [EndDate] > [StartDate]");
            });
            e.Property(x => x.PassingScore).HasDefaultValue(50);

            // Sınavı olan kategori yanlışlıkla silinemesin.
            e.HasOne(x => x.Category)
             .WithMany(c => c.Exams)
             .HasForeignKey(x => x.CategoryId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Question>(e =>
        {
            e.Property(x => x.Text).IsRequired().HasMaxLength(2000);
            e.ToTable(t => t.HasCheckConstraint("CK_Question_Points", "[Points] BETWEEN 1 AND 100"));

            e.HasOne(x => x.Exam)
             .WithMany(x => x.Questions)
             .HasForeignKey(x => x.ExamId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Option>(e =>
        {
            e.Property(x => x.Text).IsRequired().HasMaxLength(500);

            e.HasOne(x => x.Question)
             .WithMany(q => q.Options)
             .HasForeignKey(x => x.QuestionId)
             .OnDelete(DeleteBehavior.Cascade);

            // Bir soruda en fazla bir doğru cevap (veritabanı düzeyinde güvence).
            e.HasIndex(x => x.QuestionId)
             .IsUnique()
             .HasFilter("[IsCorrect] = 1")
             .HasDatabaseName("UX_Option_Question_SingleCorrect");
        });

        modelBuilder.Entity<ExamAttempt>(e =>
        {
            e.Property(x => x.UserId).IsRequired();
            e.Property(x => x.QuestionOrder).HasMaxLength(4000);

            // Her öğrenci bir sınava bir kez girer.
            e.HasIndex(x => new { x.UserId, x.ExamId })
             .IsUnique()
             .HasDatabaseName("UX_ExamAttempt_User_Exam");

            // Girişi olan sınav veya kullanıcı yanlışlıkla silinemesin.
            e.HasOne(x => x.Exam)
             .WithMany(x => x.Attempts)
             .HasForeignKey(x => x.ExamId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.User)
             .WithMany()
             .HasForeignKey(x => x.UserId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AttemptAnswer>(e =>
        {
            // Bir denemede her soru için tek cevap kaydı.
            e.HasIndex(x => new { x.AttemptId, x.QuestionId })
             .IsUnique()
             .HasDatabaseName("UX_AttemptAnswer_Attempt_Question");

            // Deneme silinirse cevapları da silinir.
            e.HasOne(x => x.Attempt)
             .WithMany(a => a.Answers)
             .HasForeignKey(x => x.AttemptId)
             .OnDelete(DeleteBehavior.Cascade);

            // SQL Server'da birden fazla cascade yolu olmasın diye Restrict.
            e.HasOne(x => x.Question)
             .WithMany()
             .HasForeignKey(x => x.QuestionId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.SelectedOption)
             .WithMany()
             .HasForeignKey(x => x.SelectedOptionId)
             .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
