using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

public class CategoriesController : AdminControllerBase
{
    private readonly ICategoryRepository _categories;
    private readonly IExamRepository _exams;

    public CategoriesController(ICategoryRepository categories, IExamRepository exams)
    {
        _categories = categories;
        _exams = exams;
    }

    public async Task<IActionResult> Index()
    {
        var list = (await _categories.GetAllWithExamsAsync())
            .Select(c => new CategoryViewModel
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                ExamCount = c.Exams.Count
            })
            .ToList();

        return View(list);
    }

    [HttpGet]
    public IActionResult Create() => View(new CategoryViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(CategoryViewModel model)
    {
        model.Name = (model.Name ?? string.Empty).Trim();

        if (ModelState.IsValid && await _categories.NameExistsAsync(model.Name))
            ModelState.AddModelError(nameof(model.Name), "Bu isimde bir kategori zaten var.");

        if (!ModelState.IsValid)
            return View(model);

        await _categories.AddAsync(new Category
        {
            Name = model.Name,
            Description = Clean(model.Description)
        });

        if (!await TrySaveAsync())
            return View(model);

        TempData["Success"] = $"“{model.Name}” kategorisi eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var category = await _categories.GetByIdAsync(id);
        if (category is null) return MissingCategory();

        return View(new CategoryViewModel { Id = category.Id, Name = category.Name, Description = category.Description });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, CategoryViewModel model)
    {
        if (id != model.Id) return MissingCategory();

        var category = await _categories.GetByIdAsync(id);
        if (category is null) return MissingCategory();

        model.Name = (model.Name ?? string.Empty).Trim();

        if (ModelState.IsValid && await _categories.NameExistsAsync(model.Name, id))
            ModelState.AddModelError(nameof(model.Name), "Bu isimde başka bir kategori zaten var.");

        if (!ModelState.IsValid)
            return View(model);

        category.Name = model.Name;
        category.Description = Clean(model.Description);

        if (!await TrySaveAsync())
            return View(model);

        TempData["Success"] = $"“{category.Name}” kategorisi güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await _categories.GetByIdAsync(id);
        if (category is null) return MissingCategory();

        var examCount = await _exams.CountAsync(e => e.CategoryId == id);
        if (examCount > 0)
        {
            TempData["Error"] = $"“{category.Name}” kategorisi silinemedi: kategoriye bağlı {examCount} sınav var. Önce sınavları silin veya başka bir kategoriye taşıyın.";
            return RedirectToAction(nameof(Index));
        }

        _categories.Remove(category);
        try
        {
            await _categories.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Kategori silinemedi. Kategoriye bağlı kayıtlar olabilir.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"“{category.Name}” kategorisi silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> TrySaveAsync()
    {
        try
        {
            await _categories.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            // Eşzamanlı aynı isim ekleme gibi veritabanı kısıtı ihlalleri
            ModelState.AddModelError(string.Empty, "Kayıt yapılamadı. Aynı isimde bir kategori olabilir; lütfen tekrar deneyin.");
            return false;
        }
    }

    private IActionResult MissingCategory()
    {
        TempData["Error"] = "Kategori bulunamadı. Silinmiş olabilir.";
        return RedirectToAction(nameof(Index));
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
