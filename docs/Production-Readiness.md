# CEMS Production Readiness

## Deployment authority

Production infrastructure, database migration, and application release require separate authorization:

- Azure resource/database provisioning: authorized Azure operator.
- EF Core migration execution: reviewed migration operator with migration SQL identity.
- Application deployment: GitHub Actions CD using `AZURE_WEBAPP_PUBLISH_PROFILE`.
- Runtime identity: separate least-privilege SQL login with read/write permissions, no schema-owner role.

## Required host configuration

- `ASPNETCORE_ENVIRONMENT=Production`
- `ConnectionStrings__DefaultConnection`
- `SeedAccounts__Administrator__Email`
- `SeedAccounts__Administrator__Password`
- `SeedAccounts__Organizer__Email`
- `SeedAccounts__Organizer__Password`

The deployment workflow does not commit secrets. Configure them as protected repository/environment or App Service settings.

## Release evidence

CI produces a `cems-release.zip` and SHA-256 digest. Deployment must use the artifact from the passing CI run and preserve test logs.
