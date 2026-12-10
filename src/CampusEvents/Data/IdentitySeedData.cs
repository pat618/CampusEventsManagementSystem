using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Data;

public static class IdentitySeedData
{
	private const string ExistingOrganizerId = "seed-organizer-001";
	private const string ClassroomAdministratorId = "seed-administrator-001";

	public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
	{
		var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
		var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
		var context = services.GetRequiredService<ApplicationDbContext>();

		var administratorEmail = configuration["SeedAccounts:Administrator:Email"];
		var administratorPassword = configuration["SeedAccounts:Administrator:Password"];
		var organizerEmail = configuration["SeedAccounts:Organizer:Email"];
		var organizerPassword = configuration["SeedAccounts:Organizer:Password"];

		if (string.IsNullOrWhiteSpace(administratorEmail) || string.IsNullOrWhiteSpace(administratorPassword)
			|| string.IsNullOrWhiteSpace(organizerEmail) || string.IsNullOrWhiteSpace(organizerPassword))
		{
			throw new InvalidOperationException("Configure both classroom accounts in Development user secrets.");
		}

		var normalizedAdministratorEmail = userManager.NormalizeEmail(administratorEmail);
		var normalizedOrganizerEmail = userManager.NormalizeEmail(organizerEmail);
		if (string.Equals(normalizedAdministratorEmail, normalizedOrganizerEmail, StringComparison.Ordinal))
		{
			throw new InvalidOperationException("Administrator and Organizer seed emails must be different.");
		}

		var accountIdentifiers = await context.Users.AsNoTracking()
			.Select(user => new { user.Id, user.Email, user.UserName })
			.ToListAsync();

		foreach (var account in accountIdentifiers)
		{
			var normalizedEmail = userManager.NormalizeEmail(account.Email ?? string.Empty);
			var normalizedName = userManager.NormalizeName(account.UserName ?? string.Empty);
			var normalizedAdministratorName = userManager.NormalizeName(administratorEmail);
			var normalizedOrganizerName = userManager.NormalizeName(organizerEmail);

			if ((normalizedEmail == normalizedAdministratorEmail || normalizedName == normalizedAdministratorName)
				&& account.Id != ClassroomAdministratorId)
			{
				throw new InvalidOperationException("Administrator identity conflicts with an existing account.");
			}

			if ((normalizedEmail == normalizedOrganizerEmail || normalizedName == normalizedOrganizerName)
				&& account.Id != ExistingOrganizerId)
			{
				throw new InvalidOperationException("Organizer identity conflicts with an existing account.");
			}
		}

		await EnsureRoleAsync(roleManager, RoleNames.Administrator);
		await EnsureRoleAsync(roleManager, RoleNames.Organizer);
		await EnsureUserAsync(userManager, ClassroomAdministratorId, administratorEmail,
			administratorPassword, "CEMS Administrator", RoleNames.Administrator);
		await EnsureUserAsync(userManager, ExistingOrganizerId, organizerEmail,
			organizerPassword, "Campus Events Office", RoleNames.Organizer);
	}

	private static async Task EnsureRoleAsync(RoleManager<IdentityRole> roleManager, string roleName)
	{
		if (await roleManager.RoleExistsAsync(roleName)) return;
		EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(roleName)),
			$"creating role '{roleName}'");
	}

	private static async Task EnsureUserAsync(
		UserManager<ApplicationUser> userManager,
		string id,
		string email,
		string password,
		string displayName,
		string role)
	{
		var user = await userManager.FindByIdAsync(id);
		if (user is null)
		{
			user = new ApplicationUser
			{
				Id = id,
				UserName = email,
				Email = email,
				DisplayName = displayName
			};
			EnsureSucceeded(await userManager.CreateAsync(user, password), $"creating account '{email}'");
		}
		else
		{
			user.SecurityStamp ??= Guid.NewGuid().ToString();
			user.UserName = email;
			user.Email = email;
			user.DisplayName = displayName;
			EnsureSucceeded(await userManager.UpdateAsync(user), $"updating account '{email}'");

			if (!await userManager.HasPasswordAsync(user))
			{
				EnsureSucceeded(await userManager.AddPasswordAsync(user, password),
					$"adding password for '{email}'");
			}
		}

		if (!await userManager.IsInRoleAsync(user, role))
		{
			EnsureSucceeded(await userManager.AddToRoleAsync(user, role), $"assigning role '{role}'");
		}
	}

	private static void EnsureSucceeded(IdentityResult result, string operation)
	{
		if (result.Succeeded) return;
		throw new InvalidOperationException(
			$"Identity seeding failed while {operation}: " +
			string.Join("; ", result.Errors.Select(error => error.Description)));
	}
}
