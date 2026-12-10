using System.Net;
using System.Text.RegularExpressions;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace CampusEvents.Tests;

public class OrganizerEventHttpTests
{
	private const string OwnerEmail = "owner@example.test";
	private const string OtherEmail = "other@example.test";
	private const string ParticipantEmail = "participant@example.test";
	private const string Password = "CampusTestPassword1!";

	private static FakeTimeProvider Clock()
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone(
			"CemsOrganizerUtcMinus4", TimeSpan.FromHours(-4),
			"CEMS fixed UTC-04 test zone", "CEMS fixed UTC-04 test zone"));
		return clock;
	}

	private static WebApplicationFactory<Program> CreateHost(IsolatedSqlServerDatabase database)
	{
		return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.UseSetting("ConnectionStrings:DefaultConnection", database.ConnectionString);
			var directory = new DirectoryInfo(AppContext.BaseDirectory);
			while (directory is not null)
			{
				var candidate = Path.Combine(directory.FullName, "src", "CampusEvents");
				if (File.Exists(Path.Combine(candidate, "CampusEvents.csproj")))
				{
					builder.UseContentRoot(candidate);
					break;
				}
				directory = directory.Parent;
			}
			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
				services.RemoveAll<ApplicationDbContext>();
				services.AddDbContext<ApplicationDbContext>(options =>
					options.UseSqlServer(database.ConnectionString));
				services.RemoveAll<TimeProvider>();
				services.AddSingleton<TimeProvider>(Clock());
			});
		});
	}

	private static HttpClient Browser(WebApplicationFactory<Program> host)
	{
		return host.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
			HandleCookies = true,
			BaseAddress = new Uri("https://localhost")
		});
	}

	private static async Task<string> TokenAsync(HttpClient browser, string path)
	{
		var response = await browser.GetAsync(path);
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var html = await response.Content.ReadAsStringAsync();
		var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
		Assert.True(match.Success);
		return WebUtility.HtmlDecode(match.Groups[1].Value);
	}

	private static Uri Location(HttpResponseMessage response)
	{
		Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
		var raw = Assert.IsType<Uri>(response.Headers.Location);
		return raw.IsAbsoluteUri ? raw : new Uri(new Uri("https://localhost"), raw);
	}

	private static async Task SignInAsync(HttpClient browser, string email)
	{
		var token = await TokenAsync(browser, "/Account/Login");
		var response = await browser.PostAsync("/Account/Login", new FormUrlEncodedContent(
			new Dictionary<string, string>
			{
				["Email"] = email,
				["Password"] = Password,
				["ReturnUrl"] = "/Events/Manage",
				["__RequestVerificationToken"] = token
			}));
		Assert.Equal("/Events/Manage", Location(response).AbsolutePath);
	}

	private static async Task<(string ownerId, string otherId)> AccountsAsync(WebApplicationFactory<Program> host)
	{
		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
		Assert.True((await roles.CreateAsync(new IdentityRole(RoleNames.Organizer))).Succeeded);

		async Task<ApplicationUser> AddAsync(string email, bool organizer)
		{
			var user = new ApplicationUser { UserName = email, Email = email, DisplayName = email };
			Assert.True((await users.CreateAsync(user, Password)).Succeeded);
			if (organizer)
			{
				Assert.True((await users.AddToRoleAsync(user, RoleNames.Organizer)).Succeeded);
			}
			return user;
		}

		var owner = await AddAsync(OwnerEmail, true);
		var other = await AddAsync(OtherEmail, true);
		await AddAsync(ParticipantEmail, false);
		return (owner.Id, other.Id);
	}

	private static async Task<int> CategoryAsync(IsolatedSqlServerDatabase database)
	{
		await using var db = database.CreateContext();
		var category = new Category { Name = "Academic" };
		db.Categories.Add(category);
		await db.SaveChangesAsync();
		return category.Id;
	}

	private static async Task<int> EventAsync(
		IsolatedSqlServerDatabase database,
		int categoryId,
		string ownerId,
		string title,
		EventStatus status)
	{
		await using var db = database.CreateContext();
		var item = new Event
		{
			Title = title,
			Description = "Existing description",
			Location = "Library Room 7",
			CategoryId = categoryId,
			StartDateTime = new DateTime(2026, 5, 1, 10, 0, 0),
			EndDateTime = new DateTime(2026, 5, 1, 12, 0, 0),
			Capacity = 30,
			CreatedAt = new DateTime(2026, 4, 1, 9, 0, 0),
			OrganizerId = ownerId,
			Status = status
		};
		db.Events.Add(item);
		await db.SaveChangesAsync();
		return item.Id;
	}

	private static Dictionary<string, string> ValidFields(int categoryId, string token)
	{
		return new Dictionary<string, string>
		{
			["Title"] = "Robotics Workshop",
			["Description"] = "Hands-on lab",
			["CategoryId"] = categoryId.ToString(),
			["Location"] = "Engineering Hall",
			["StartDateTime"] = "2026-05-08T10:00",
			["EndDateTime"] = "2026-05-08T12:00",
			["Capacity"] = "40",
			["__RequestVerificationToken"] = token
		};
	}

	[Fact]
	public async Task Manage_RoleAndOwnerScoping_IsEnforced()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		var (ownerId, otherId) = await AccountsAsync(host);
		var category = await CategoryAsync(database);
		await EventAsync(database, category, ownerId, "My Draft", EventStatus.Draft);
		await EventAsync(database, category, ownerId, "My Published", EventStatus.Published);
		await EventAsync(database, category, otherId, "Private Rival Draft", EventStatus.Draft);

		using var anonymous = Browser(host);
		Assert.Equal("/Account/Login",
			Location(await anonymous.GetAsync("/Events/Manage")).AbsolutePath);

		using var organizer = Browser(host);
		await SignInAsync(organizer, OwnerEmail);
		var response = await organizer.GetAsync("/Events/Manage");
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var html = await response.Content.ReadAsStringAsync();
		Assert.Contains("My Draft", html);
		Assert.Contains("My Published", html);
		Assert.DoesNotContain("Private Rival Draft", html);
	}

	[Fact]
	public async Task Create_ValidPost_AssignsOwnerStatusAndCreatedAt()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		var clock = Clock();
		using var host = CreateHost(database);
		var (ownerId, _) = await AccountsAsync(host);
		var category = await CategoryAsync(database);

		using var browser = Browser(host);
		await SignInAsync(browser, OwnerEmail);
		var fields = ValidFields(category, await TokenAsync(browser, "/Events/Create"));
		fields["OrganizerId"] = "forged-owner";
		fields["Status"] = "Published";
		fields["CreatedAt"] = "2000-01-01T00:00";

		var response = await browser.PostAsync("/Events/Create",
			new FormUrlEncodedContent(fields));
		Assert.Equal("/Events/Manage", Location(response).AbsolutePath);

		await using var db = database.CreateContext();
		var created = await db.Events.SingleAsync(item => item.Title == "Robotics Workshop");
		Assert.Equal(ownerId, created.OrganizerId);
		Assert.Equal(EventStatus.Draft, created.Status);
		Assert.Equal(40, created.Capacity);
		Assert.Equal(category, created.CategoryId);
	}

	[Theory]
	[InlineData("required")]
	[InlineData("time")]
	[InlineData("capacity")]
	[InlineData("category")]
	public async Task Create_InvalidInput_RedisplaysWithoutWrite(string invalid)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		var (ownerId, _) = await AccountsAsync(host);
		var category = await CategoryAsync(database);
		await EventAsync(database, category, ownerId, "Stable Existing Draft", EventStatus.Draft);

		using var browser = Browser(host);
		await SignInAsync(browser, OwnerEmail);
		var fields = ValidFields(category, await TokenAsync(browser, "/Events/Create"));
		switch (invalid)
		{
			case "required": fields["Title"] = ""; break;
			case "time": fields["EndDateTime"] = "2026-05-08T09:00"; break;
			case "capacity": fields["Capacity"] = "0"; break;
			case "category": fields["CategoryId"] = "999999"; break;
		}

		var response = await browser.PostAsync("/Events/Create",
			new FormUrlEncodedContent(fields));
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var html = await response.Content.ReadAsStringAsync();
		Assert.Contains("Engineering Hall", html);
		Assert.Contains("validation-summary", html);

		await using var db = database.CreateContext();
		Assert.Equal(1, await db.Events.CountAsync());
	}

	[Theory]
	[InlineData("foreign", EventStatus.Draft)]
	[InlineData("published", EventStatus.Published)]
	[InlineData("cancelled", EventStatus.Cancelled)]
	public async Task Edit_ForeignOrIneligibleEvent_IsRejected(
		string kind, EventStatus status)
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		var (ownerId, otherId) = await AccountsAsync(host);
		var category = await CategoryAsync(database);
		var id = await EventAsync(
			database,
			category,
			kind == "foreign" ? otherId : ownerId,
			"Protected Original Event",
			status);

		using var browser = Browser(host);
		await SignInAsync(browser, OwnerEmail);
		var get = await browser.GetAsync($"/Events/Edit/{id}");
		if (kind == "foreign")
		{
			Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
		}
		else if (kind == "published")
		{
			Assert.Equal(HttpStatusCode.OK, get.StatusCode);
		}
		else
		{
			Assert.Equal(HttpStatusCode.Redirect, get.StatusCode);
		}

		var fields = ValidFields(category, await TokenAsync(browser, "/Events/Create"));
		fields["Title"] = "Forged Update";
		var response = await browser.PostAsync($"/Events/Edit/{id}",
			new FormUrlEncodedContent(fields));
		if (kind == "foreign")
		{
			Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
		}
		else
		{
			Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
		}
	}

	[Fact]
	public async Task Edit_OwnedDraft_ValidUpdateAndInvalidPost_PreserveBoundaries()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		var (ownerId, otherId) = await AccountsAsync(host);
		var category = await CategoryAsync(database);
		var id = await EventAsync(database, category, ownerId, "Original Draft", EventStatus.Draft);

		using var browser = Browser(host);
		await SignInAsync(browser, OwnerEmail);
		var token = await TokenAsync(browser, $"/Events/Edit/{id}");
		var fields = ValidFields(category, token);
		fields["Title"] = "Saved Draft Update";
		fields["OrganizerId"] = otherId;
		fields["Status"] = "Published";

		var saved = await browser.PostAsync($"/Events/Edit/{id}",
			new FormUrlEncodedContent(fields));
		Assert.Equal("/Events/Manage", Location(saved).AbsolutePath);

		await using var db = database.CreateContext();
		var persisted = await db.Events.SingleAsync(item => item.Id == id);
		Assert.Equal("Saved Draft Update", persisted.Title);
		Assert.Equal(ownerId, persisted.OrganizerId);
		Assert.Equal(EventStatus.Draft, persisted.Status);

		var invalidToken = await TokenAsync(browser, $"/Events/Edit/{id}");
		var invalid = ValidFields(category, invalidToken);
		invalid["Title"] = "Not Persisted";
		invalid["EndDateTime"] = "2026-05-08T08:00";
		var rejected = await browser.PostAsync($"/Events/Edit/{id}",
			new FormUrlEncodedContent(invalid));
		Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

		await db.Entry(persisted).ReloadAsync();
		Assert.Equal("Saved Draft Update", persisted.Title);
		Assert.Equal(ownerId, persisted.OrganizerId);
		Assert.Equal(EventStatus.Draft, persisted.Status);
	}
}
