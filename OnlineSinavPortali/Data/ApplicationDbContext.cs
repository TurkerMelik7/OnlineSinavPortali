using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Admin> Admins => Set<Admin>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Option> Options => Set<Option>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Admin>(e =>
        {
            e.Property(x => x.Username).IsRequired().HasMaxLength(50);
            e.Property(x => x.PasswordHash).IsRequired().HasMaxLength(256);
            e.Property(x => x.FullName).IsRequired().HasMaxLength(100);
            e.HasIndex(x => x.Username).IsUnique();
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
            e.ToTable(t => t.HasCheckConstraint("CK_Exam_DurationMinutes", "[DurationMinutes] BETWEEN 1 AND 600"));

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
    }
}
