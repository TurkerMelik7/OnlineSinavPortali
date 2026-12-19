using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Cli;

/// <summary>
/// Sunum için örnek veri ekler: kategoriler, sınavlar (soru ve şıklarıyla), demo öğrenciler ve son 2 haftaya yayılmış
/// teslim edilmiş denemeler. Mevcut veriyi silmez ve değiştirmez; tekrar çalıştırıldığında kopya oluşturmaz
/// (kategori adına, sınav başlığına, kullanıcı adına ve (öğrenci, sınav) çiftine göre atlar).
/// Demo öğrencilerin parolası komut çalışırken gizli girilir; koda veya repoya yazılmaz.
/// (Bir konsol aracıdır; controller değildir, bu yüzden doğrudan DbContext kullanır.)
/// </summary>
public static class SeedDemoCommand
{
    private const int RandomSeed = 20261219; // aynı veri her seferinde aynı şekilde üretilsin

    // string.GetHashCode() süreçler arasında değişir; sabit (FNV-1a) bir özet gerekir.
    private static int StableSeed(string examTitle, string userName)
    {
        unchecked
        {
            var hash = (uint)2166136261 ^ (uint)RandomSeed;
            foreach (var ch in examTitle + "|" + userName)
                hash = (hash ^ ch) * 16777619;
            return (int)hash;
        }
    }

    public static async Task<int> RunAsync(IServiceProvider rootServices)
    {
        using var scope = rootServices.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var users = sp.GetRequiredService<UserManager<AppUser>>();
        var scoring = sp.GetRequiredService<IExamScoringService>();
        var nowUtc = sp.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;

        Console.WriteLine("=== Demo verisi ekle ===");

        if (!await db.Database.CanConnectAsync())
        {
            Console.Error.WriteLine("Hata: Veritabanına bağlanılamadı. Bağlantı dizesini ve SQL Server'ın çalıştığını kontrol edin.");
            return 1;
        }
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pending.Count > 0)
        {
            Console.Error.WriteLine("Hata: Uygulanmamış migration var. Önce şunu çalıştırın: dotnet ef database update --project OnlineSinavPortali");
            return 1;
        }

        // ---------- 1) Demo öğrenciler ----------
        var demoNames = DemoData.Students.Select(s => s.UserName).ToList();
        var existingUsers = await users.Users.Where(u => demoNames.Contains(u.UserName!)).ToListAsync();
        var missing = DemoData.Students.Where(s => existingUsers.All(u => u.UserName != s.UserName)).ToList();

        var createdUsers = new List<AppUser>();
        if (missing.Count > 0)
        {
            Console.WriteLine($"{missing.Count} demo öğrenci oluşturulacak. Hepsi için ortak bir parola belirleyin.");
            var password = ConsoleInput.ReadSecret("Demo öğrenci parolası: ");
            var confirm = ConsoleInput.ReadSecret("Parola (tekrar): ");
            if (!string.Equals(password, confirm, StringComparison.Ordinal))
            {
                Console.Error.WriteLine("Hata: Parolalar eşleşmiyor.");
                return 1;
            }

            foreach (var student in missing)
            {
                var user = new AppUser
                {
                    UserName = student.UserName,
                    Email = $"{student.UserName}@{DemoData.EmailDomain}",
                    EmailConfirmed = true,
                    FullName = student.FullName,
                    IsActive = true,
                    CreatedAt = nowUtc.AddDays(-student.RegisteredDaysAgo)
                };

                // Parola kuralları (uzunluk, rakam, büyük/küçük harf) Identity tarafından denetlenir.
                var created = await users.CreateAsync(user, password);
                if (!created.Succeeded)
                {
                    foreach (var error in created.Errors) Console.Error.WriteLine($"Hata: {error.Description}");
                    Console.Error.WriteLine($"Şu ana kadar {createdUsers.Count} demo öğrenci oluşturuldu; komutu tekrar çalıştırabilirsiniz.");
                    return 1;
                }

                var role = await users.AddToRoleAsync(user, AppRoles.Ogrenci);
                if (!role.Succeeded)
                {
                    await users.DeleteAsync(user); // rolsüz kullanıcı kalmasın
                    foreach (var error in role.Errors) Console.Error.WriteLine($"Hata: {error.Description}");
                    return 1;
                }
                createdUsers.Add(user);
            }
        }

        // ---------- 2) Kategoriler, sınavlar, sorular ----------
        int newCategories = 0, newExams = 0, newQuestions = 0;
        foreach (var demoCategory in DemoData.Categories)
        {
            var category = await db.Categories.FirstOrDefaultAsync(c => c.Name == demoCategory.Name);
            if (category is null)
            {
                category = new Category { Name = demoCategory.Name, Description = demoCategory.Description };
                db.Categories.Add(category);
                await db.SaveChangesAsync();
                newCategories++;
            }

            foreach (var demoExam in demoCategory.Exams)
            {
                if (await db.Exams.AnyAsync(e => e.Title == demoExam.Title)) continue; // zaten var: dokunma

                var exam = BuildExam(demoExam, category, nowUtc);
                db.Exams.Add(exam);
                await db.SaveChangesAsync();
                newExams++;
                newQuestions += exam.Questions.Count;
            }
        }

        // ---------- 3) Teslim edilmiş denemeler ----------
        var demoUsers = await users.Users.Where(u => demoNames.Contains(u.UserName!)).ToListAsync();
        var demoIds = demoUsers.Select(u => u.Id).ToList();
        var attemptedPairs = (await db.ExamAttempts.Where(a => demoIds.Contains(a.UserId))
                .Select(a => new { a.UserId, a.ExamId }).ToListAsync())
            .Select(a => (a.UserId, a.ExamId)).ToHashSet();

        var demoExams = DemoData.Categories.SelectMany(c => c.Exams).ToList();
        var demoTitles = demoExams.Select(e => e.Title).ToList();
        var examsByTitle = (await db.Exams
                .Include(e => e.Questions).ThenInclude(q => q.Options)
                .Where(e => demoTitles.Contains(e.Title))
                .AsSplitQuery()
                .ToListAsync())
            .ToDictionary(e => e.Title);

        // Her (sınav, öğrenci) çifti için kararlar (katılıyor mu, hangi cevaplar, ne zaman) yalnızca çiftin kendisinden
        // türetilen sabit bir tohumdan gelir: komut tekrar çalıştırıldığında aynı çiftler aynı sonucu verir, yenisi eklenmez.
        int newAttempts = 0, autoSubmitted = 0, passed = 0;
        for (var examIndex = 0; examIndex < demoExams.Count; examIndex++)
        {
            if (!examsByTitle.TryGetValue(demoExams[examIndex].Title, out var exam)) continue;

            for (var studentIndex = 0; studentIndex < DemoData.Students.Length; studentIndex++)
            {
                var student = DemoData.Students[studentIndex];
                var user = demoUsers.FirstOrDefault(u => u.UserName == student.UserName);
                if (user is null || attemptedPairs.Contains((user.Id, exam.Id))) continue;

                var random = new Random(StableSeed(exam.Title, student.UserName));
                if (random.NextDouble() >= 0.78) continue; // bu öğrenci bu sınava girmemiş

                var sequence = examIndex * DemoData.Students.Length + studentIndex + 1;
                var attempt = DemoAttemptFactory.Create(exam, user, student, sequence, nowUtc, random, scoring);
                if (attempt is null) continue;

                attempt.Exam = null; // izlenen sınav ve kullanıcı nesnelerini yeniden eklemeyelim
                attempt.User = null;
                db.ExamAttempts.Add(attempt);
                newAttempts++;
                if (attempt.IsAutoSubmitted) autoSubmitted++;
                if (attempt.IsPassed) passed++;
            }
        }
        await db.SaveChangesAsync();

        // ---------- Özet ----------
        Console.WriteLine();
        Console.WriteLine("Eklenenler:");
        Console.WriteLine($"  Kategori      : {newCategories} yeni ({DemoData.Categories.Length - newCategories} zaten vardı)");
        Console.WriteLine($"  Sınav         : {newExams} yeni ({demoTitles.Count - newExams} zaten vardı), {newQuestions} soru");
        Console.WriteLine($"  Demo öğrenci  : {createdUsers.Count} yeni ({DemoData.Students.Length - createdUsers.Count} zaten vardı)");
        Console.WriteLine($"  Deneme        : {newAttempts} teslim edilmiş deneme ({passed} geçti, {newAttempts - passed} kaldı, {autoSubmitted} otomatik teslim)");
        if (createdUsers.Count + newExams + newAttempts == 0)
            Console.WriteLine("Eklenecek yeni bir şey yoktu; demo verisi zaten yüklü.");
        else
            Console.WriteLine("Demo öğrenciler: demo1 ... demo" + DemoData.Students.Length + " (e-posta: demoN@" + DemoData.EmailDomain + ", parola: az önce belirlediğiniz).");
        return 0;
    }

    private static Exam BuildExam(DemoExam demo, Category category, DateTime nowUtc)
    {
        var (start, end) = demo.Window switch
        {
            DemoWindow.Running => ((DateTime?)nowUtc.AddDays(-10), (DateTime?)nowUtc.AddDays(20)),
            DemoWindow.Upcoming => (nowUtc.AddDays(3), nowUtc.AddDays(10)),
            DemoWindow.Closed => (nowUtc.AddDays(-30), nowUtc.AddDays(-2)),
            _ => ((DateTime?)null, (DateTime?)null)
        };

        var exam = new Exam
        {
            Title = demo.Title,
            Description = demo.Description,
            DurationMinutes = demo.DurationMinutes,
            PassingScore = demo.PassingScore,
            ShuffleQuestions = demo.ShuffleQuestions,
            ShuffleOptions = demo.ShuffleOptions,
            IsActive = demo.IsActive,
            StartDate = start.HasValue ? DateTime.SpecifyKind(start.Value, DateTimeKind.Utc) : null,
            EndDate = end.HasValue ? DateTime.SpecifyKind(end.Value, DateTimeKind.Utc) : null,
            CreatedAt = nowUtc.AddDays(-21),
            Category = category
        };

        for (var i = 0; i < demo.Questions.Length; i++)
        {
            var q = demo.Questions[i];
            exam.Questions.Add(new Question
            {
                Text = q.Text,
                Points = q.Points,
                Order = i + 1,
                Options = q.Options.Select((text, k) => new Option { Text = text, IsCorrect = k == q.CorrectIndex }).ToList()
            });
        }
        return exam;
    }
}
