# Campus Events Management System (CEMS)

Course Project #1 — server-rendered ASP.NET Core MVC application.

## Prerequisites

- .NET 10.x SDK

## Run from the solution folder

```cmd
dotnet build
dotnet test
dotnet run --project src/CampusEvents
```

If you want to use HTTPS run:

```cmd
dotnet dev-certs https --trust
```

once, from then on only this:

```cmd
dotnet run --project src/CampusEvents --launch-profile https
```

If dependency restore reports a vulnerability, inspect the package advisory. Update the affected direct dependency to a compatible patched version, then rebuild and retest.

```cmd
dotnet package update --vulnerable --project src/CampusEvents
```

Open the URL printed by the application and select Events.

## Current scope

The application includes the Lesson 02 EF Core data model and public Event catalog:

- EF Core SQL Server entities for Events, Categories, and organizer references
- `InitialCemsCatalog` migration and Development seed data
- published, upcoming catalog filtering with chronological and ID tie-breaker ordering
- server-rendered Event Details and controlled 404 responses
- isolated SQL Server xUnit catalog and Details regressions

## Lesson 03

The public `/Events` catalog now supports:

- title/location search
- Category filtering
- 10, 25, or 50 Event page sizes
- deterministic paging with normalized page numbers
- state-preserving First, Previous, Next, and Last links
- readable no-results and invalid-page-size responses

## Lesson 04

The application now includes ASP.NET Core Identity account workflows:

- registration and login with validation and generic credential errors
- protected `/Participant` access
- antiforgery-protected logout
- Administrator and Organizer roles
- Development-only classroom account and role seeding
- signed-in navigation and Participant identity display
- HTTP-hosted authentication and role authorization regressions

## Lesson 05

The application now includes protected Organizer Event management:

- owned-Event management across all statuses
- Draft-only Edit actions
- allowlisted Create/Edit input models
- server-assigned owner, Draft status, and creation time
- Category existence, chronology, and positive-capacity validation
- antiforgery-protected Create/Edit POST actions

## Lesson 02 verification

Run the solution build and tests from the solution root:

```cmd
dotnet build
dotnet test
```

The tests require an authorized SQL Server test endpoint. On Windows, install SQL Server Express LocalDB.
No `CEMS_TEST_SQLSERVER` setting is required for the default `(localdb)\MSSQLLocalDB` instance.

For an alternate test-only SQL Server instance, set `CEMS_TEST_SQLSERVER` to a connection targeting
the `master` database. The test fixture creates GUID-named databases and drops only the databases
it creates. Never point this fixture at an application or production database.

# Capstone delivery

## Build and test

```cmd
dotnet restore CampusEvents.slnx
dotnet build CampusEvents.slnx -c Release
dotnet test tests/CampusEvents.Tests/CampusEvents.Tests.csproj -c Release
```

## Deployment

GitHub Actions CI runs on pull requests and pushes to `main` or `lesson-10`, builds Release, runs the SQL Server regression suite, and packages the artifact. CD runs from `main` and deploys with repository secrets:

- `AZURE_WEBAPP_NAME`
- `AZURE_WEBAPP_PUBLISH_PROFILE`

Working deployment URL: **Pending authorized Azure provisioning**

## Release evidence

- Release artifact: `artifacts/CampusEvents-Release.zip` (generated locally, excluded from Git)
- SHA-256: `6B3808AD39BB9F835BDC83A14F22A91E7E506D8E224864E793EB1E0664F5ED91`
- Release test result: 29 passed, 0 failed

## Repository evidence

- [Requirements Traceability Matrix](RTM.MD)
- [Production Readiness](docs/Production-Readiness.md)
- [Operations SOP](docs/Operations-SOP.md)
- [Recovery and Incident Response](docs/Recovery-and-Incident-Response.md)
