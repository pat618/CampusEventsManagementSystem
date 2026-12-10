using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Services;

internal static class EventWriteLock
{
    public static Task<Event?> LoadAsync(ApplicationDbContext context, int eventId)
    {
        if (context.Database.CurrentTransaction is null)
            throw new InvalidOperationException("An Event write requires an active transaction.");

        return context.Events
            .FromSqlInterpolated($"SELECT * FROM [Events] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {eventId}")
            .SingleOrDefaultAsync();
    }
}
