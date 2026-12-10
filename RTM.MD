# CEMS Requirements Traceability Matrix

| Requirement | Implementation | Verification evidence | Status |
|---|---|---|---|
| UC-001 / FR-SRH-001–009 | Public catalog search/filter/paging and Details | `EventsControllerTests`, live `/Events` smoke checks | Implemented/Verified |
| UC-002 / FR-ACC-001–007 | Identity registration, login, logout, protected access | `AuthenticationHttpTests` | Implemented/Verified |
| UC-003 | Participant registration, capacity, duplicate and cancellation | `RegistrationsController`, `RegistrationService`, SQL unique index | Implemented |
| UC-004 | My Registrations and cancellation | `RegistrationsController.Mine/Cancel` | Implemented |
| UC-005 | Organizer Create/Edit/Publish/Cancel/Delete | `EventsController` lifecycle actions | Implemented |
| UC-006 | Authorized participant projection | `EventsController.Registrations` and Registrations view | Implemented |
| UC-007 | Administrator users/categories | `AdminUsersController`, `AdminCategoriesController` | Implemented |
| UC-008 | Administrator cross-owner oversight/cancellation | `AdminController.Events/CancelEvent` | Implemented |
| NFR-SEC-001–005 | Roles, ownership, antiforgery, generic login errors | Authentication and lifecycle HTTP tests | Implemented/Verified |
| NFR-REL-001–003 | EF Core migrations, restricted foreign keys, transaction/locking | SQL Server test fixture and migration | Implemented/Verified |
| AC-010 | Cumulative automated SQL Server tests | 29 tests passed in local release verification | Passed |

## Lesson 9 hardening changes

| Control | Implementation | Evidence |
|---|---|---|
| Account abuse prevention | Fixed window per Login or Register POST action and remote address | `AuthenticationHttpTests.AccountPostBudget_RejectsSixthLoginAndKeepsOtherRoutesAvailable` is compiled and awaits CI execution |
| Bounded HTTP logging | `Program.cs` records method, path, final status and duration | Field allowlist reviewed in source. Runtime log review pending |

## Verification record

- Build result: 0 warnings, 0 errors.
- Test result: 29 passed, 0 failed.
- SQL Server: isolated SQL Server Express database per test; migrations applied against real SQL Server.
- Deployment status: deployment workflow prepared; working Azure URL and host evidence must be inserted after an authorized Azure deployment.
