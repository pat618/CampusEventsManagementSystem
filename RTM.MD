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

## SRS v1.4.0 requirement coverage

The ranges below are inclusive. Automated evidence is limited to the named tests and live evidence to the observed operations.

| Requirement IDs | Repository implementation | Evidence and remaining checks |
|---|---|---|
| FR-ACC-001–007 / AC-002 | AccountController, Identity configuration and account views | Account registration, duplicate-account refusal, generic login error, local return and logout are covered by AuthenticationHttpTests. Production registration and Organizer/Administrator sign-in were exercised. |
| FR-SRH-001–007, FR-SRH-009 / AC-001 | EventsController.Index and Details, event list/detail views and page view models | EventsControllerTests cover search, category filtering, deterministic order, paging and empty-state behavior. Eleven demo listings displayed two pages on Azure. |
| FR-SRH-008 / FR-EVT-009–010 | EventsController.Cancel, Details and status-aware catalog query | Review the Cancelled record by direct link and verify registration is unavailable during the recorded walkthrough. |
| FR-EVT-001–008, FR-EVT-011 / AC-003 | EventsController.Create, Manage, Edit, Publish and DeleteConfirmed, EventInputModel and EventWriteLock | OrganizerEventHttpTests cover create, invalid submissions, ownership and draft edits. Live draft creation and publication were exercised. Eligible deletion, cancellation and published-capacity edit still need separate recorded evidence. |
| FR-REG-001–005 / AC-005 | RegistrationsController.Register, RegistrationService and unique registration index | LastSeat_AllowsOneRegistrationAndRejectsDuplicate verifies the persisted capacity and duplicate guards. Record the full HTTP confirmation flow and eligibility boundaries separately. |
| FR-REG-006–008 / AC-004 | RegistrationsController.Mine and Cancel, registration queries and EventWriteLock | Record the participant list, cancellation response and the released seat. |
| FR-REG-009–010 / AC-006 | EventsController.Registrations and OrganizerRegistrationViewModel | Live foreign draft access produced Event Not Found for an Organizer-only session. The populated roster and counts still need a separate live demonstration. |
| FR-ADM-001–002, FR-ADM-005–007 / AC-007 | AdminUsersController, AdminCategoriesController and category constraints | CI verifies Administrator navigation and role gating. Production checks confirmed category creation and Organizer access grant/removal. Category edit/delete and referenced-category refusal still need evidence. |
| FR-ADM-003–004 / AC-007 | AdminController.Events and CancelEvent, AdminEventsViewModel and oversight view | Exercise all-owner oversight and cancel an eligible event while retaining page size in the recording. |
| NFR-SEC-001–005 / AC-009 | Server-side roles and ownership, ASP.NET Core Identity, antiforgery, configured managed identity and exception handler | Authorization, validation, generic login responses and antiforgery covered in CI. GitHub uses OIDC and the Web App connects to SQL without a password. Production exception-body and runtime log checks are pending. |
| NFR-PER-001–002 | EventsController.Index applies filtering and bounded paging in SQL | Paging regression passed. The two-second performance target with the specified 500-event / 2,000-registration dataset remains unmeasured. |
| NFR-USA-001–004 / NFR-ACC-001–003 | Razor navigation, validation, status messages, labeled controls and pagination | Live keyboard operation was used to navigate the catalog and publish demo events. A complete accessibility and form-feedback review remains pending. |
| NFR-REL-001–003 / AC-008 | EF Core persistence, relational constraints and EventWriteLock | Production category/event data was retained across page loads. SQL Server integration tests verify the final-seat invariant and rejected duplicate writes. A dedicated restart/persistence run and additional concurrent workflow tests remain pending. |
| NFR-COM-001–002 / AC-011 | Server-rendered Razor and responsive site stylesheet | Desktop Chromium smoke check observed. A second browser engine and a mobile-width review remain pending. |
| AC-010 | CampusEvents.Tests solution project and GitHub CI | 32 regression tests passed, including final-seat capacity and an authorization-sensitive workflow. See the CI run linked above. |
| AC-012 | Azure App Service, Azure SQL and CEMS CD | Deployment and live public catalog verified. The two recordings document the remaining end-to-end checks. |
| AC-013 | README and deployment runbooks | README includes solution commands, Azure setup, OIDC configuration and live URL. |

## Repository history evidence

| Lessons | Existing checkpoint |
|---|---|
| 1–5 | [MVC, catalog, Identity and Organizer baseline](/pat618/CampusEventsManagementSystem/commit/5c0a45d) |
| 6–8 | [Event lifecycle, registrations and administration](/pat618/CampusEventsManagementSystem/commit/5911abc) |
| 9 | [Account and logging hardening](/pat618/CampusEventsManagementSystem/commit/670b57b) and [Event coordination and regressions](/pat618/CampusEventsManagementSystem/commit/c7d2f18) |
| 10 | [CI-gated Azure OIDC deployment](/pat618/CampusEventsManagementSystem/commit/712784f) and [verified live URL](/pat618/CampusEventsManagementSystem/commit/3cbdb7f) |

The available repository history groups multiple early lessons into shared checkpoints.
