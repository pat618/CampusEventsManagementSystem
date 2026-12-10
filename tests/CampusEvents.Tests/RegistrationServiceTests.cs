using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace CampusEvents.Tests;

public class RegistrationServiceTests
{
    [Fact]
    public async Task LastSeat_AllowsOneRegistrationAndRejectsDuplicate()
    {
        await using var database = await IsolatedSqlServerDatabase.CreateAsync();
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
        var now = clock.GetLocalNow().DateTime;
        int eventId;
        await using (var context = database.CreateContext())
        {
            var organizer = new ApplicationUser { Id = "organizer", DisplayName = "Organizer" };
            var category = new Category { Name = "Workshops" };
            context.Users.AddRange(organizer,
                new ApplicationUser { Id = "first", DisplayName = "First participant" },
                new ApplicationUser { Id = "second", DisplayName = "Second participant" });
            context.Categories.Add(category);
            await context.SaveChangesAsync();

            var eventItem = new Event
            {
                Title = "One-seat workshop",
                Description = "Registration capacity regression",
                Location = "Campus",
                StartDateTime = now.AddDays(1),
                EndDateTime = now.AddDays(1).AddHours(1),
                CreatedAt = now,
                Capacity = 1,
                Status = EventStatus.Published,
                CategoryId = category.Id,
                OrganizerId = organizer.Id
            };
            context.Events.Add(eventItem);
            await context.SaveChangesAsync();
            eventId = eventItem.Id;
        }

        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var results = await Task.WhenAll(
            new RegistrationService(first, clock).TryRegisterAsync("first", eventId),
            new RegistrationService(second, clock).TryRegisterAsync("second", eventId));

        Assert.Single(results, status => status == RegistrationAttemptStatus.Success);
        Assert.Single(results, status => status == RegistrationAttemptStatus.Full);
        await using var verify = database.CreateContext();
        var registration = await verify.Registrations.AsNoTracking().SingleAsync();
        Assert.Equal(eventId, registration.EventId);
        Assert.Equal(RegistrationAttemptStatus.Duplicate,
            await new RegistrationService(verify, clock).TryRegisterAsync(registration.UserId, eventId));
        Assert.Equal(1, await verify.Registrations.CountAsync());
    }
}
