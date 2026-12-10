using CampusEvents.Controllers;
using CampusEvents.Models;
using CampusEvents.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CampusEvents.Tests;

public class EventsControllerTests
{
	private static FakeTimeProvider FixedClock()
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		var zone = TimeZoneInfo.CreateCustomTimeZone(
			"CemsFixedUtcMinus4", TimeSpan.FromHours(-4), "CEMS fixed UTC-04 test zone",
			"CEMS fixed UTC-04 test zone");
		clock.SetLocalTimeZone(zone);
		return clock;
	}

	private static Event MakeEvent(string title, EventStatus status, DateTime start, int categoryId, string organizerId, string location = "Campus Student Center")
	{
		return new Event
		{
			Title = title,
			Description = "CEMS relational regression example",
			Location = location,
			StartDateTime = start,
			EndDateTime = start.AddHours(2),
			Capacity = 50,
			Status = status,
			CreatedAt = start.AddDays(-7),
			CategoryId = categoryId,
			OrganizerId = organizerId
		};
	}

	[Fact]
	public async Task Index_ReturnsPublishedUpcomingEventsInChronologicalOrder()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		Assert.Equal(new DateTime(2026, 4, 15, 12, 0, 0), now);
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();

		int sameTimeAId;
		int sameTimeBId;
		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Academic" };
			var organizer = new ApplicationUser
			{
				Id = "catalog-test-organizer",
				DisplayName = "Campus Events Office"
			};
			arrange.Categories.Add(category);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();

			var sameTimeA = MakeEvent("Same-Time A", EventStatus.Published, now.AddDays(3), category.Id, organizer.Id);
			var sameTimeB = MakeEvent("Same-Time B", EventStatus.Published, now.AddDays(3), category.Id, organizer.Id);
			arrange.Events.AddRange(
				MakeEvent("Later Workshop", EventStatus.Published, now.AddDays(10), category.Id, organizer.Id),
				MakeEvent("Earlier Seminar", EventStatus.Published, now.AddDays(2), category.Id, organizer.Id),
				sameTimeB,
				sameTimeA,
				MakeEvent("Starts Now", EventStatus.Published, now, category.Id, organizer.Id),
				MakeEvent("Draft Planning", EventStatus.Draft, now.AddDays(3), category.Id, organizer.Id),
				MakeEvent("Cancelled Mixer", EventStatus.Cancelled, now.AddDays(4), category.Id, organizer.Id),
				MakeEvent("Past Panel", EventStatus.Published, now.AddDays(-2), category.Id, organizer.Id));
			await arrange.SaveChangesAsync();
			sameTimeAId = sameTimeA.Id;
			sameTimeBId = sameTimeB.Id;
		}

		await using var verify = database.CreateContext();
		var controller = new EventsController(NullLogger<EventsController>.Instance, verify, clock);
		var view = Assert.IsType<ViewResult>(await controller.Index(null, null, null, null));
		var model = Assert.IsType<EventSearchViewModel>(view.Model);
		var events = model.Events;

		var expectedTiedOrder = new[] { (Id: sameTimeAId, Title: "Same-Time A"),
			(Id: sameTimeBId, Title: "Same-Time B") }.OrderBy(item => item.Id).ToArray();
		var expectedTitles = new[] { "Earlier Seminar", expectedTiedOrder[0].Title,
			expectedTiedOrder[1].Title, "Later Workshop" };

		Assert.Equal(expectedTitles, events.Select(item => item.Title));
		Assert.Equal(expectedTiedOrder.Select(item => item.Id), events.Skip(1).Take(2).Select(item => item.Id));
		Assert.All(events, item => Assert.Equal(EventStatus.Published, item.Status));
		Assert.All(events, item => Assert.Equal("Academic", item.Category.Name));
	}

	[Fact]
	public async Task Index_SearchAndCategory_ReturnsOnlyMatchingPublicEvents()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();

		int academicId;
		await using (var arrange = database.CreateContext())
		{
			var academic = new Category { Name = "Academic" };
			var social = new Category { Name = "Social" };
			var organizer = new ApplicationUser
			{
				Id = "filter-test-organizer",
				DisplayName = "Student Learning Office"
			};
			arrange.Categories.AddRange(academic, social);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();
			academicId = academic.Id;

			arrange.Events.AddRange(
				MakeEvent("Library Workshop", EventStatus.Published, now.AddDays(2), academic.Id, organizer.Id),
				MakeEvent("Study Skills", EventStatus.Published, now.AddDays(3), academic.Id, organizer.Id, "Library Annex"),
				MakeEvent("Library Mixer", EventStatus.Published, now.AddDays(4), social.Id, organizer.Id),
				MakeEvent("Library Draft", EventStatus.Draft, now.AddDays(5), academic.Id, organizer.Id),
				MakeEvent("Library Archive", EventStatus.Published, now.AddDays(-2), academic.Id, organizer.Id));
			await arrange.SaveChangesAsync();
		}

		await using var verify = database.CreateContext();
		var controller = new EventsController(NullLogger<EventsController>.Instance, verify, clock)
		{
			ControllerContext = new ControllerContext
			{
				HttpContext = new DefaultHttpContext
				{
					Request = { QueryString = new QueryString("?search=Library&categoryId=" + academicId) }
				}
			}
		};

		var view = Assert.IsType<ViewResult>(await controller.Index("Library", academicId, 1, 10));
		var model = Assert.IsType<EventSearchViewModel>(view.Model);

		Assert.Equal(new[] { "Library Workshop", "Study Skills" }, model.Events.Select(item => item.Title));
		Assert.Equal(2, model.TotalCount);
		Assert.Equal(1, model.TotalPages);
		Assert.Equal("Library", model.Search);
		Assert.Equal(academicId, model.CategoryId);
		Assert.Equal(10, model.PageSize);
	}

	[Theory]
	[InlineData(10, 6, 5)]
	[InlineData(25, 3, 5)]
	[InlineData(50, 2, 5)]
	public async Task Index_Pagination_UsesAllowedSizesAndStableBoundaries(
		int pageSize, int expectedPages, int expectedLastPageCount)
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();

		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Academic" };
			var organizer = new ApplicationUser
			{
				Id = "paging-test-organizer",
				DisplayName = "Campus Programs"
			};
			arrange.Categories.Add(category);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();

			for (var number = 1; number <= 55; number++)
			{
				arrange.Events.Add(MakeEvent(
					$"Campus Workshop {number:00}",
					EventStatus.Published,
					now.AddDays(1 + (number - 1) / 2),
					category.Id,
					organizer.Id));
			}
			await arrange.SaveChangesAsync();
		}

		await using var verify = database.CreateContext();
		var controller = new EventsController(NullLogger<EventsController>.Instance, verify, clock);
		controller.ControllerContext = new ControllerContext
		{
			HttpContext = new DefaultHttpContext
			{
				Request = { QueryString = new QueryString($"?page=999&pageSize={pageSize}") }
			}
		};

		var view = Assert.IsType<ViewResult>(await controller.Index(null, null, 999, pageSize));
		var model = Assert.IsType<EventSearchViewModel>(view.Model);

		Assert.Equal(55, model.TotalCount);
		Assert.Equal(expectedPages, model.TotalPages);
		Assert.Equal(expectedPages, model.CurrentPage);
		Assert.Equal(expectedLastPageCount, model.Events.Count);
		Assert.Equal(pageSize, model.PageSize);
		Assert.Equal(new[] { 10, 25, 50 }, model.PageSizeOptions);
	}

	[Theory]
	[InlineData(null, 1)]
	[InlineData(0, 1)]
	[InlineData(-3, 1)]
	[InlineData(999, 2)]
	public async Task Index_PageNumber_NormalizesAgainstFilteredMatches(int? requestedPage, int expectedPage)
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		int academicId;

		await using (var arrange = database.CreateContext())
		{
			var academic = new Category { Name = "Academic" };
			var organizer = new ApplicationUser
			{
				Id = "page-boundary-organizer",
				DisplayName = "Campus Office"
			};
			arrange.Categories.Add(academic);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();
			academicId = academic.Id;

			for (var number = 1; number <= 11; number++)
			{
				arrange.Events.Add(MakeEvent(
					$"Academic Workshop {number:00}",
					EventStatus.Published,
					now.AddDays(number),
					academic.Id,
					organizer.Id));
			}
			await arrange.SaveChangesAsync();
		}

		await using var verify = database.CreateContext();
		var controller = new EventsController(NullLogger<EventsController>.Instance, verify, clock)
		{
			ControllerContext = new ControllerContext
			{
				HttpContext = new DefaultHttpContext
				{
					Request = { QueryString = new QueryString("?search=Academic") }
				}
			}
		};

		var view = Assert.IsType<ViewResult>(await controller.Index("Academic", academicId, requestedPage, 10));
		var model = Assert.IsType<EventSearchViewModel>(view.Model);

		Assert.Equal(11, model.TotalCount);
		Assert.Equal(2, model.TotalPages);
		Assert.Equal(expectedPage, model.CurrentPage);
		Assert.Equal(expectedPage == 2 ? 1 : 10, model.Events.Count);
	}

	[Fact]
	public async Task Index_NoPublicMatches_NormalizesPageAndReturnsEmptyState()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();

		await using (var arrange = database.CreateContext())
		{
			var academic = new Category { Name = "Academic" };
			var organizer = new ApplicationUser
			{
				Id = "zero-results-organizer",
				DisplayName = "CEMS Test Organizer"
			};
			arrange.Categories.Add(academic);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();

			arrange.Events.Add(MakeEvent(
				"Secret Research",
				EventStatus.Draft,
				now.AddDays(3),
				academic.Id,
				organizer.Id));
			await arrange.SaveChangesAsync();
		}

		await using var verify = database.CreateContext();
		var controller = new EventsController(NullLogger<EventsController>.Instance, verify, clock)
		{
			ControllerContext = new ControllerContext
			{
				HttpContext = new DefaultHttpContext()
			}
		};

		var view = Assert.IsType<ViewResult>(await controller.Index("Secret", null, 999, 10));
		var model = Assert.IsType<EventSearchViewModel>(view.Model);

		Assert.Empty(model.Events);
		Assert.Equal(0, model.TotalCount);
		Assert.Equal(0, model.TotalPages);
		Assert.Equal(1, model.CurrentPage);
		Assert.Equal(10, model.PageSize);
	}

	[Fact]
	public async Task Details_DraftOrMissing_ReturnsEventNotFoundWith404()
	{
		var clock = FixedClock();
		var now = clock.GetLocalNow().DateTime;
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		int draftId;

		await using (var arrange = database.CreateContext())
		{
			var category = new Category { Name = "Social" };
			var organizer = new ApplicationUser
			{
				Id = "details-test-organizer",
				DisplayName = "Student Activities"
			};
			arrange.Categories.Add(category);
			arrange.Users.Add(organizer);
			await arrange.SaveChangesAsync();
			var draft = MakeEvent("Unpublished Mixer", EventStatus.Draft, now.AddDays(5), category.Id, organizer.Id);
			arrange.Events.Add(draft);
			await arrange.SaveChangesAsync();
			draftId = draft.Id;
		}

		await using var verify = database.CreateContext();
		foreach (int requestedId in new[] { draftId, int.MaxValue })
		{
			var controller = new EventsController(NullLogger<EventsController>.Instance, verify, clock)
			{
				ControllerContext = new ControllerContext
				{
					HttpContext = new DefaultHttpContext()
				}
			};
			var result = Assert.IsType<ViewResult>(await controller.Details(requestedId));
			Assert.Equal("EventNotFound", result.ViewName);
			Assert.Equal(StatusCodes.Status404NotFound, controller.Response.StatusCode);
		}
	}
}
