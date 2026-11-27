using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Repositories;

public interface IAdminRepository : IRepository<Admin>
{
    Task<Admin?> GetByUsernameAsync(string username);
}

public interface ICategoryRepository : IRepository<Category>
{
    Task<List<Category>> GetAllWithExamsAsync();
    Task<bool> NameExistsAsync(string name, int? excludeId = null);
}

public interface IExamRepository : IRepository<Exam>
{
    Task<List<Exam>> GetAllWithCategoryAsync();
    Task<List<Exam>> GetByCategoryAsync(int categoryId);
    Task<List<Exam>> GetRecentAsync(int count);
    Task<Exam?> GetWithQuestionsAsync(int id);
}

public interface IQuestionRepository : IRepository<Question>
{
    Task<List<Question>> GetByExamAsync(int examId);
    Task<Question?> GetWithOptionsAsync(int id);
    Task<int> GetNextOrderAsync(int examId);

    /// <summary>
    /// Soru metnini ve seçenekleri tek işlemde günceller. Tek-doğru-cevap indeksi ihlal edilmesin diye
    /// önce tüm seçenekler "yanlış" yapılıp kaydedilir, sonra doğru olan işaretlenir (transaction içinde).
    /// </summary>
    Task UpdateWithOptionsAsync(Question question, IReadOnlyList<(string Text, bool IsCorrect)> options);
}

public class AdminRepository : GenericRepository<Admin>, IAdminRepository
{
    public AdminRepository(ApplicationDbContext context) : base(context) { }

    public Task<Admin?> GetByUsernameAsync(string username) =>
        _set.FirstOrDefaultAsync(a => a.Username == username);
}

public class CategoryRepository : GenericRepository<Category>, ICategoryRepository
{
    public CategoryRepository(ApplicationDbContext context) : base(context) { }

    public Task<List<Category>> GetAllWithExamsAsync() =>
        _set.AsNoTracking().Include(c => c.Exams).OrderBy(c => c.Name).ToListAsync();

    public Task<bool> NameExistsAsync(string name, int? excludeId = null) =>
        _set.AnyAsync(c => c.Name == name && (excludeId == null || c.Id != excludeId));
}

public class ExamRepository : GenericRepository<Exam>, IExamRepository
{
    public ExamRepository(ApplicationDbContext context) : base(context) { }

    public Task<List<Exam>> GetAllWithCategoryAsync() =>
        _set.AsNoTracking().Include(e => e.Category).Include(e => e.Questions)
            .OrderByDescending(e => e.CreatedAt).ToListAsync();

    public Task<List<Exam>> GetRecentAsync(int count) =>
        _set.AsNoTracking().Include(e => e.Category).Include(e => e.Questions)
            .OrderByDescending(e => e.CreatedAt).Take(count).ToListAsync();

    public Task<List<Exam>> GetByCategoryAsync(int categoryId) =>
        _set.AsNoTracking().Where(e => e.CategoryId == categoryId).ToListAsync();

    public Task<Exam?> GetWithQuestionsAsync(int id) =>
        _set.Include(e => e.Category)
            .Include(e => e.Questions.OrderBy(q => q.Order)).ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(e => e.Id == id);
}

public class QuestionRepository : GenericRepository<Question>, IQuestionRepository
{
    public QuestionRepository(ApplicationDbContext context) : base(context) { }

    public Task<List<Question>> GetByExamAsync(int examId) =>
        _set.AsNoTracking().Include(q => q.Options)
            .Where(q => q.ExamId == examId).OrderBy(q => q.Order).ToListAsync();

    public Task<Question?> GetWithOptionsAsync(int id) =>
        _set.Include(q => q.Options).FirstOrDefaultAsync(q => q.Id == id);

    public async Task<int> GetNextOrderAsync(int examId) =>
        (await _set.Where(q => q.ExamId == examId).MaxAsync(q => (int?)q.Order) ?? 0) + 1;

    public async Task UpdateWithOptionsAsync(Question question, IReadOnlyList<(string Text, bool IsCorrect)> options)
    {
        await using var tx = await _context.Database.BeginTransactionAsync();

        // Aşama 1: metinleri güncelle, fazlalıkları sil, yenileri ekle; hiçbiri doğru işaretli kalmasın.
        var existing = question.Options.OrderBy(o => o.Id).ToList();
        for (var i = 0; i < options.Count; i++)
        {
            if (i < existing.Count)
            {
                existing[i].Text = options[i].Text;
                existing[i].IsCorrect = false;
            }
            else
            {
                question.Options.Add(new Option { Text = options[i].Text, IsCorrect = false });
            }
        }
        for (var i = options.Count; i < existing.Count; i++)
            _context.Options.Remove(existing[i]);

        await _context.SaveChangesAsync();

        // Aşama 2: doğru cevabı işaretle.
        var correctIndex = -1;
        for (var i = 0; i < options.Count; i++)
            if (options[i].IsCorrect) correctIndex = i;

        var saved = question.Options.OrderBy(o => o.Id).ToList();
        if (correctIndex >= 0 && correctIndex < saved.Count)
            saved[correctIndex].IsCorrect = true;

        await _context.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
