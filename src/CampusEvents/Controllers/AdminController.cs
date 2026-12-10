using CampusEvents.Services;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using CampusEvents.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Controllers;

[Authorize(Roles = RoleNames.Administrator)]
public class AdminController : Controller
{
	private const int DefaultPageSize = 10;
	private static readonly int[] AllowedPageSizes = [10, 25, 50];
	private readonly ApplicationDbContext _context;
	private readonly TimeProvider _timeProvider;

	public AdminController(ApplicationDbContext context, TimeProvider timeProvider)
	{
		_context = context;
		_timeProvider = timeProvider;
	}

	[HttpGet]
	public IActionResult Index() => View();

	[HttpGet]
	public async Task<IActionResult> Events(int? page, int? pageSize)
	{
		if (Request.Query.ContainsKey(nameof(pageSize)) &&
			(!pageSize.HasValue || !AllowedPageSizes.Contains(pageSize.Value)))
		{
			Response.StatusCode = StatusCodes.Status400BadRequest;
			return View("BadRequest", new ErrorPageViewModel
			{
				Title = "Invalid Page Size",
				Message = "Choose a page size of 10, 25, or 50.",
				ReturnUrl = Url.Action(nameof(Events), "Admin"),
				ReturnLabel = "Return to Administrator Event Oversight"
			});
		}

		var size = pageSize.GetValueOrDefault(DefaultPageSize);
		var query = _context.Events.AsNoTracking();
		var count = await query.CountAsync();
		var totalPages = (int)Math.Ceiling(count / (double)size);
		var current = page.GetValueOrDefault(1);
		if (current < 1) current = 1;
		if (totalPages == 0) current = 1;
		else if (current > totalPages) current = totalPages;

		var events = await query
			.Include(item => item.Category)
			.Include(item => item.Organizer)
			.OrderBy(item => item.StartDateTime)
			.ThenBy(item => item.Id)
			.Skip(((long)current - 1) > int.MaxValue ? int.MaxValue : (current - 1) * size)
			.Take(size)
			.ToListAsync();

		return View(new AdminEventsViewModel
		{
			Events = events,
			TotalCount = count,
			CurrentPage = current,
			PageSize = size,
			TotalPages = totalPages,
			PageSizeOptions = AllowedPageSizes
		});
	}

	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> CancelEvent(int id, int? page, int? pageSize)
	{
		await using var transaction = await _context.Database.BeginTransactionAsync();
		var eventItem = await EventWriteLock.LoadAsync(_context, id);
		if (eventItem is null) return NotFound();

		var returnPage = Math.Max(1, page.GetValueOrDefault(1));
		var returnSize = pageSize.HasValue && AllowedPageSizes.Contains(pageSize.Value)
			? pageSize.Value : DefaultPageSize;
		var route = new { page = returnPage, pageSize = returnSize };

		if (eventItem.Status != EventStatus.Published)
		{
			TempData["ErrorMessage"] = "Only a Published Event can be cancelled.";
			return RedirectToAction(nameof(Events), route);
		}
		if (eventItem.StartDateTime <= _timeProvider.GetLocalNow().DateTime)
		{
			TempData["ErrorMessage"] = "A Published Event can be cancelled only before it starts.";
			return RedirectToAction(nameof(Events), route);
		}

		eventItem.Status = EventStatus.Cancelled;
		await _context.SaveChangesAsync();
		await transaction.CommitAsync();
		TempData["StatusMessage"] = $"{eventItem.Title} was cancelled by an Administrator.";
		return RedirectToAction(nameof(Events), route);
	}
}
