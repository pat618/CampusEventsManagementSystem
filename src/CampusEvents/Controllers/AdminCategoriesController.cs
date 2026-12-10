using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using CampusEvents.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Controllers;

[Authorize(Roles = RoleNames.Administrator)]
public class AdminCategoriesController : Controller
{
	private readonly ApplicationDbContext _context;

	public AdminCategoriesController(ApplicationDbContext context)
	{
		_context = context;
	}

	[HttpGet]
	public async Task<IActionResult> Index()
	{
		return View(await _context.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync());
	}

	[HttpGet]
	public IActionResult Create() => View(new CategoryInputModel());

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Create(CategoryInputModel model)
	{
		await ValidateUniqueNameAsync(model);
		if (!ModelState.IsValid) return View(model);
		var category = new Category { Name = model.Name.Trim() };
		_context.Categories.Add(category);
		try
		{
			await _context.SaveChangesAsync();
		}
		catch (DbUpdateException exception) when (IsUniqueCategoryNameViolation(exception))
		{
			_context.Entry(category).State = EntityState.Detached;
			ModelState.AddModelError(nameof(model.Name), "A Category with this name already exists.");
			return View(model);
		}
		TempData["StatusMessage"] = $"{category.Name} was created.";
		return RedirectToAction(nameof(Index));
	}

	[HttpGet]
	public async Task<IActionResult> Edit(int id)
	{
		var category = await _context.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
		if (category is null) return NotFound();
		return View(new CategoryInputModel { Name = category.Name });
	}

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> Edit(int id, CategoryInputModel model)
	{
		var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == id);
		if (category is null) return NotFound();
		await ValidateUniqueNameAsync(model, id);
		if (!ModelState.IsValid) return View(model);
		category.Name = model.Name.Trim();
		try
		{
			await _context.SaveChangesAsync();
		}
		catch (DbUpdateException exception) when (IsUniqueCategoryNameViolation(exception))
		{
			_context.Entry(category).State = EntityState.Detached;
			ModelState.AddModelError(nameof(model.Name), "A Category with this name already exists.");
			return View(model);
		}
		TempData["StatusMessage"] = $"{category.Name} was updated.";
		return RedirectToAction(nameof(Index));
	}

	[HttpGet]
	public async Task<IActionResult> Delete(int id)
	{
		var category = await _context.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
		if (category is null) return NotFound();
		var inUse = await _context.Events.AnyAsync(e => e.CategoryId == id);
		return View(new CategoryDeleteViewModel
		{
			Id = category.Id,
			Name = category.Name,
			IsInUse = inUse
		});
	}

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> DeleteConfirmed(int id)
	{
		var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == id);
		if (category is null) return NotFound();
		if (await _context.Events.AnyAsync(e => e.CategoryId == id))
		{
			TempData["ErrorMessage"] = "This Category is in use and cannot be deleted.";
			return RedirectToAction(nameof(Index));
		}
		_context.Categories.Remove(category);
		try
		{
			await _context.SaveChangesAsync();
		}
		catch (DbUpdateException exception) when (IsEventCategoryReferenceViolation(exception))
		{
			_context.Entry(category).State = EntityState.Detached;
			TempData["ErrorMessage"] = "This Category is in use and cannot be deleted.";
			return RedirectToAction(nameof(Index));
		}
		TempData["StatusMessage"] = $"{category.Name} was deleted.";
		return RedirectToAction(nameof(Index));
	}

	private async Task ValidateUniqueNameAsync(CategoryInputModel model, int? excludedId = null)
	{
		if (string.IsNullOrWhiteSpace(model.Name)) return;
		var candidate = model.Name.Trim();
		var duplicate = await _context.Categories.AsNoTracking().AnyAsync(c =>
			(!excludedId.HasValue || c.Id != excludedId.Value) &&
			EF.Functions.Collate(c.Name, ApplicationDbContext.CategoryNameCollation) == candidate);
		if (duplicate)
			ModelState.AddModelError(nameof(model.Name), "A Category with this name already exists.");
	}

	private static bool IsUniqueCategoryNameViolation(DbUpdateException exception)
	{
		return exception.InnerException is SqlException error &&
			(error.Number == 2601 || error.Number == 2627);
	}

	private static bool IsEventCategoryReferenceViolation(DbUpdateException exception)
	{
		return exception.InnerException is SqlException error && error.Number == 547;
	}
}
