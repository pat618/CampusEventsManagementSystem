using System.Net;
using System.Text.RegularExpressions;
using CampusEvents.Data;
using CampusEvents.Models;
using CampusEvents.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace CampusEvents.Tests;

public class AuthenticationHttpTests
{
	private const string ParticipantEmail = "student@example.test";
	private const string ParticipantPassword = "CampusTestPassword1!";

	private static FakeTimeProvider FixedClock()
	{
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 4, 15, 16, 0, 0, TimeSpan.Zero));
		clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone(
			"CemsFixedUtcMinus4", TimeSpan.FromHours(-4),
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
				services.AddSingleton<TimeProvider>(FixedClock());
				services.AddControllersWithViews()
					.AddApplicationPart(typeof(TestOnlyOrganizerController).Assembly);
			});
		});
	}

	private static HttpClient CreateBrowser(WebApplicationFactory<Program> host)
	{
		return host.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
			HandleCookies = true,
			BaseAddress = new Uri("https://localhost")
		});
	}

	private static async Task CreateParticipantAsync(WebApplicationFactory<Program> host)
	{
		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var user = new ApplicationUser
		{
			UserName = ParticipantEmail,
			Email = ParticipantEmail,
			DisplayName = "Student Tester"
		};
		var result = await users.CreateAsync(user, ParticipantPassword);
		Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(error => error.Description)));
	}

	private static async Task<string> AntiforgeryTokenAsync(HttpClient browser, string path)
	{
		var response = await browser.GetAsync(path);
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var html = await response.Content.ReadAsStringAsync();

		foreach (Match input in Regex.Matches(html, @"<input\b[^>]*>", RegexOptions.IgnoreCase))
		{
			var name = Regex.Match(input.Value, @"\bname\s*=\s*['""]([^'""]+)['""]", RegexOptions.IgnoreCase);
			if (!name.Success || name.Groups[1].Value != "__RequestVerificationToken") continue;
			var value = Regex.Match(input.Value, @"\bvalue\s*=\s*['""]([^'""]+)['""]", RegexOptions.IgnoreCase);
			Assert.True(value.Success);
			return WebUtility.HtmlDecode(value.Groups[1].Value);
		}

		throw new InvalidOperationException($"Missing antiforgery token on {path}");
	}

	private static Uri RedirectLocation(HttpResponseMessage response)
	{
		Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
		var location = Assert.IsType<Uri>(response.Headers.Location);
		return location.IsAbsoluteUri ? location : new Uri(new Uri("https://localhost"), location);
	}

	private static async Task SignInAsync(HttpClient browser, string? returnUrl = "/Participant")
	{
		var token = await AntiforgeryTokenAsync(browser, "/Account/Login");
		var response = await browser.PostAsync("/Account/Login", new FormUrlEncodedContent(
			new Dictionary<string, string>
			{
				["Email"] = ParticipantEmail,
				["Password"] = ParticipantPassword,
				["ReturnUrl"] = returnUrl ?? string.Empty,
				["__RequestVerificationToken"] = token
			}));
		RedirectLocation(response);
	}

	[Fact]
	public async Task Anonymous_ParticipantRequest_RedirectsToLoginWithLocalReturnUrl()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		using var browser = CreateBrowser(host);

		var response = await browser.GetAsync("/Participant");
		var location = RedirectLocation(response);
		Assert.Equal("/Account/Login", location.AbsolutePath);
		Assert.Equal("/Participant", QueryHelpers.ParseQuery(location.Query)["ReturnUrl"].ToString());
	}

	[Fact]
	public async Task AuthenticatedParticipant_CanAccessParticipantPage()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		await CreateParticipantAsync(host);
		using var browser = CreateBrowser(host);

		await SignInAsync(browser);
		var response = await browser.GetAsync("/Participant");
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var html = await response.Content.ReadAsStringAsync();
		Assert.Contains("Participant Area", html);
		Assert.Contains(ParticipantEmail, html);
	}

	[Fact]
	public async Task Participant_IsDeniedOrganizerEndpoint()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		await CreateParticipantAsync(host);
		using var browser = CreateBrowser(host);
		await SignInAsync(browser);

		var response = await browser.GetAsync("/__test-only/organizer");
		Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
	}

	[Fact]
	public async Task OrganizerRole_AllowsTestOnlyEndpoint()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		await CreateParticipantAsync(host);

		using (var scope = host.Services.CreateScope())
		{
			var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
			var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
			Assert.True((await roles.CreateAsync(new IdentityRole(RoleNames.Organizer))).Succeeded);
			var user = await users.FindByEmailAsync(ParticipantEmail);
			Assert.NotNull(user);
			Assert.True((await users.AddToRoleAsync(user, RoleNames.Organizer)).Succeeded);
		}

		using var browser = CreateBrowser(host);
		await SignInAsync(browser);
		var response = await browser.GetAsync("/__test-only/organizer");
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
	}

	[Fact]
	public async Task AdminPages_RequireAdministratorMembership()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		await CreateParticipantAsync(host);

		using var participant = CreateBrowser(host);
		await SignInAsync(participant);
		using var denied = await participant.GetAsync("/Admin/Events");
		Assert.StartsWith("/Account/AccessDenied", RedirectLocation(denied).AbsolutePath);

		using var scope = host.Services.CreateScope();
		var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		var account = Assert.IsType<ApplicationUser>(await users.FindByEmailAsync(ParticipantEmail));
		Assert.True((await roles.CreateAsync(new IdentityRole(RoleNames.Administrator))).Succeeded);
		Assert.True((await users.AddToRoleAsync(account, RoleNames.Administrator)).Succeeded);

		using var administrator = CreateBrowser(host);
		await SignInAsync(administrator);
		using var events = await administrator.GetAsync("/Admin/Events");
		using var categories = await administrator.GetAsync("/AdminCategories");
		using var accounts = await administrator.GetAsync("/AdminUsers");
		Assert.Equal(HttpStatusCode.OK, events.StatusCode);
		Assert.Equal(HttpStatusCode.OK, categories.StatusCode);
		Assert.Equal(HttpStatusCode.OK, accounts.StatusCode);
	}

	[Fact]
	public async Task AccountPostBudget_RejectsSixthLoginAndKeepsOtherRoutesAvailable()
	{
		using var host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment("Testing");
			builder.UseSetting("ConnectionStrings:DefaultConnection",
				"Server=(localdb)\\MSSQLLocalDB;Database=unused;Integrated Security=True");
		});
		using var browser = CreateBrowser(host);
		var token = await AntiforgeryTokenAsync(browser, "/Account/Login");
		for (var attempt = 0; attempt < 6; attempt++)
		{
			using var request = new FormUrlEncodedContent(
				new Dictionary<string, string> { ["__RequestVerificationToken"] = token });
			using var response = await browser.PostAsync("/Account/Login", request);
			Assert.Equal(attempt < 5 ? HttpStatusCode.OK : HttpStatusCode.TooManyRequests,
				response.StatusCode);
			if (attempt == 5)
			{
				Assert.Contains("Too many attempts", await response.Content.ReadAsStringAsync());
			}
		}

		var registrationToken = await AntiforgeryTokenAsync(browser, "/Account/Register");
		using var registration = new FormUrlEncodedContent(
			new Dictionary<string, string> { ["__RequestVerificationToken"] = registrationToken });
		using var registrationResponse = await browser.PostAsync("/Account/Register", registration);
		Assert.Equal(HttpStatusCode.OK, registrationResponse.StatusCode);
	}

	[Fact]
	public async Task DuplicateRegistration_IsRejectedWithoutSecondAccount()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		using var browser = CreateBrowser(host);

		async Task<HttpResponseMessage> RegisterAsync()
		{
			var token = await AntiforgeryTokenAsync(browser, "/Account/Register");
			return await browser.PostAsync("/Account/Register", new FormUrlEncodedContent(
				new Dictionary<string, string>
				{
					["DisplayName"] = "New Student",
					["Email"] = "newstudent@example.test",
					["Password"] = ParticipantPassword,
					["ConfirmPassword"] = ParticipantPassword,
					["__RequestVerificationToken"] = token
				}));
		}

		using var first = await RegisterAsync();
		Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
		using var second = await RegisterAsync();
		Assert.Equal(HttpStatusCode.OK, second.StatusCode);
		Assert.Contains("already taken", await second.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

		using var scope = host.Services.CreateScope();
		var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
		Assert.Equal(1, await users.Users.CountAsync());
	}

	[Fact]
	public async Task UnknownEmailAndWrongPassword_ShowSameGenericError()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		await CreateParticipantAsync(host);
		using var browser = CreateBrowser(host);

		async Task<string> AttemptAsync(string email, string password)
		{
			var token = await AntiforgeryTokenAsync(browser, "/Account/Login");
			var response = await browser.PostAsync("/Account/Login", new FormUrlEncodedContent(
				new Dictionary<string, string>
				{
					["Email"] = email,
					["Password"] = password,
					["ReturnUrl"] = "/Participant",
					["__RequestVerificationToken"] = token
				}));
			Assert.Equal(HttpStatusCode.OK, response.StatusCode);
			return await response.Content.ReadAsStringAsync();
		}

		var unknown = await AttemptAsync("unknown@example.test", "IncorrectPassword1!");
		var wrong = await AttemptAsync(ParticipantEmail, "IncorrectPassword1!");
		Assert.Contains("Invalid login attempt.", unknown);
		Assert.Contains("Invalid login attempt.", wrong);
	}

	[Fact]
	public async Task ExternalReturnUrl_FallsBackToEvents()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		await CreateParticipantAsync(host);
		using var browser = CreateBrowser(host);

		var token = await AntiforgeryTokenAsync(browser, "/Account/Login");
		var response = await browser.PostAsync("/Account/Login", new FormUrlEncodedContent(
			new Dictionary<string, string>
			{
				["Email"] = ParticipantEmail,
				["Password"] = ParticipantPassword,
				["ReturnUrl"] = "https://attacker.example/path",
				["__RequestVerificationToken"] = token
			}));
		Assert.Equal("/Events", RedirectLocation(response).AbsolutePath);
	}

	[Fact]
	public async Task Logout_MissingTokenRejectedAndTokenizedLogoutEndsSession()
	{
		await using var database = await IsolatedSqlServerDatabase.CreateAsync();
		using var host = CreateHost(database);
		await CreateParticipantAsync(host);
		using var browser = CreateBrowser(host);
		await SignInAsync(browser);

		var withoutToken = await browser.PostAsync("/Account/Logout",
			new FormUrlEncodedContent(new Dictionary<string, string>()));
		Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
		Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Participant")).StatusCode);

		var token = await AntiforgeryTokenAsync(browser, "/Participant");
		var logout = await browser.PostAsync("/Account/Logout", new FormUrlEncodedContent(
			new Dictionary<string, string>
			{
				["__RequestVerificationToken"] = token
			}));
		RedirectLocation(logout);

		var afterLogout = await browser.GetAsync("/Participant");
		Assert.Equal("/Account/Login", RedirectLocation(afterLogout).AbsolutePath);
	}
}
