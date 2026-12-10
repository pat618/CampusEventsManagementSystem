using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Services;

public enum RegistrationAttemptStatus
{
	Success,
	EventNotFound,
	Unavailable,
	Duplicate,
	Full
}

public class RegistrationService
{
	private readonly ApplicationDbContext _context;
	private readonly TimeProvider _timeProvider;

	public RegistrationService(ApplicationDbContext context, TimeProvider timeProvider)
	{
		_context = context;
		_timeProvider = timeProvider;
	}

	public async Task<RegistrationAttemptStatus> TryRegisterAsync(string userId, int eventId)
{
		await using var transaction = await _context.Database.BeginTransactionAsync();
		var eventItem = await _context.Events
			.FromSqlInterpolated($"SELECT * FROM [Events] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {eventId}")
			.SingleOrDefaultAsync();

		if (eventItem is null)
		{
			await transaction.RollbackAsync();
			return RegistrationAttemptStatus.EventNotFound;
		}

		var now = _timeProvider.GetLocalNow().DateTime;
		if (eventItem.Status != EventStatus.Published || eventItem.StartDateTime <= now)
		{
			await transaction.RollbackAsync();
			return RegistrationAttemptStatus.Unavailable;
		}

		if (await _context.Registrations.AnyAsync(r => r.UserId == userId && r.EventId == eventId))
		{
			await transaction.RollbackAsync();
			return RegistrationAttemptStatus.Duplicate;
		}

		var count = await _context.Registrations.CountAsync(r => r.EventId == eventId);
		if (count >= eventItem.Capacity)
		{
			await transaction.RollbackAsync();
			return RegistrationAttemptStatus.Full;
		}

		_context.Registrations.Add(new Registration
		{
			UserId = userId,
			EventId = eventId,
			CreatedAt = now
		});

		try
		{
			await _context.SaveChangesAsync();
			await transaction.CommitAsync();
			return RegistrationAttemptStatus.Success;
		}
		catch (DbUpdateException exception) when (IsUniqueViolation(exception))
		{
			await transaction.RollbackAsync();
			_context.ChangeTracker.Clear();
			return RegistrationAttemptStatus.Duplicate;
		}
	}

	private static bool IsUniqueViolation(DbUpdateException exception)
	{
		return exception.InnerException is SqlException sql &&
			(sql.Number == 2601 || sql.Number == 2627);
	}
}
