# CEMS Requirements Traceability Matrix

| Requirement | Implementation | Verification evidence | Status |
|---|---|---|---|
| UC-001 / FR-SRH-001–009 | Public catalog, search, filtering, paging and event details | `EventsControllerTests` and Azure HTTPS smoke test at `/Events` | Automated coverage and live endpoint verified |
| UC-002 / FR-ACC-001–007 | ASP.NET Core Identity accounts, sign-in, sign-out and protected routes | `AuthenticationHttpTests` | Automated coverage verified |
| UC-003 | Participant registration, duplicate prevention and capacity | `RegistrationsController`, `RegistrationService`, SQL unique index and `LastSeat_AllowsOneRegistrationAndRejectsDuplicate` | Concurrent last seat and duplicate refusal verified in CI |
| UC-004 | Participant reviews and cancels own registration | `RegistrationsController.Mine/Cancel` and shared Event lock | Live cancellation and released-capacity demonstration pending |
| UC-005 | Organizer creates, edits, publishes, cancels and deletes eligible events | `EventsController`, `OrganizerEventHttpTests` and `EventWriteLock` | Ownership and form tests passed; full lifecycle demonstration pending |
| UC-006 | Organizer sees participant roster, count and remaining capacity | `EventsController.Registrations` and Registrations view | Live organizer roster demonstration pending |
| UC-007 | Administrator manages Organizer access and Categories | `AdminUsersController`, `AdminCategoriesController` and `AdminPages_RequireAdministratorMembership` | Role-based page access verified in CI; mutation demonstration pending |
| UC-008 | Administrator browses and cancels eligible events across owners | `AdminController.Events/CancelEvent` | Authorization tested; live cancellation demonstration pending |
| NFR-SEC-001–005 | Role checks, owner checks, antiforgery and generic sign-in errors | Authentication and organizer HTTP tests | Automated coverage verified for tested scenarios |
| NFR-REL-001–003 | EF Core migrations, restricted foreign keys and serialized Event writes | Isolated SQL Server test databases, final-seat regression and applied Azure SQL migrations | Schema and final-seat evidence verified; cross-workflow concurrency demonstration pending |
| AC-010 | Cumulative regression suite | [GitHub CI with 32 passing tests](https://github.com/pat618/CampusEventsManagementSystem/actions/runs/48638669872) | Passed |

## Lesson 9 hardening evidence

| Control | Implementation | Evidence |
|---|---|---|
| Account abuse prevention | Fixed window per account action and remote address | `AccountPostBudget_RejectsSixthLoginAndKeepsOtherRoutesAvailable` passed in CI |
| Bounded HTTP logging | Method, path, final status and duration allowlist in `Program.cs` | Configuration reviewed in source; runtime log review pending |
| BR-EVT-009 / FR-EVT-004 / FR-EVT-006 | Published capacity floor checked against persisted registrations under Event write lock | `EventsController.Edit`; dedicated HTTP regression pending |
| Event write coordination | Registration, cancellation and lifecycle mutations use the same SQL Server Event-row lock | `EventWriteLock`; final-seat regression passed, cross-workflow verification pending |

## Lesson 10 deployment evidence

- [Successful GitHub Actions CD run](https://github.com/pat618/CampusEventsManagementSystem/actions/runs/48689056461) for commit `3cbdb7f`. CI passed, OIDC authenticated, Azure accepted the Release ZIP, and the HTTPS smoke test passed.
- [Live Azure catalog](https://campusevents-hgb6g9anhbc9f2ef.spaincentral-01.azurewebsites.net/Events). The app connects to Azure SQL using its managed identity and the deployed schema.
- The smoke test verifies the catalog endpoint. The capstone video records the complete workflows, including their authorization and persistence checks.
