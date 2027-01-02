# Integration Tests

Backend integration tests use xUnit v3, `FastEndpoints.Testing`, Shouldly, and Testcontainers. They run the real API against real PostgreSQL and Redis containers; Keycloak and authentication are replaced by deterministic test seams.

## Structure

```text
Club.Tests/IntegrationTests/
├── Features/<Feature>/<Behavior>Tests.cs   # endpoint and workflow tests
├── Data/<Behavior>Tests.cs                 # seed data tests
├── Jobs/<Behavior>Tests.cs                 # background job tests
├── Fixtures/                               # AppFixture, TestDatabase, auth/Keycloak fakes
├── Usings.cs                               # global usings (Xunit, Shouldly, FastEndpoints.Testing)
└── appsettings.Testing.json                # test config; connection strings come from containers
```

Tests are named `<Behavior>Tests.cs` and live under `Features/<Feature>/` (or `Data/`/`Jobs/`). Put shared helpers in `Fixtures/`.

## Test data builders

Use [`Fixtures/TestData.cs`](./Fixtures/TestData.cs) for common entity graphs instead of hand-copying required fields: `TestData.User`, `Outlet`, `Facility`, `Slot`, `Contract`, `SlotContract`, `Extra`, `Voucher`, `VoucherFacility`, `Wallet`, `WalletGrant`, plus async helpers `CreateFacilityAsync`, `CreateVoucherAsync`, `GetOrCreateWalletAsync`, and `AssignManagerRoleAsync`. Defaults generate unique names, slugs, and ids; async helpers take the test cancellation token. Add small builders to `TestData` when a new graph repeats across tests rather than introducing a generic framework.

Create a new endpoint slice/test skeleton with `mise run new:endpoint -- <Feature> <Action>` (see the feature skill).

## Fixture and test seams

- `[Collection("AppFixture collection")]` shares one `AppFixture` instance across a test class; inject it with `public class MyTests(AppFixture app)`. `AppFixture` extends `FastEndpoints.Testing.AppFixture<Program>` and implements `IAsyncLifetime`.
- `PreSetupAsync` starts Postgres 18 and Redis 7 Testcontainers (Redis starts because the API connects eagerly). `ConfigureApp` loads `appsettings.Testing.json`, overrides `ConnectionStrings:DefaultConnection` and `ConnectionStrings:Redis` with the container strings, and sets the `Testing` environment.
- `SetupAsync` applies EF Core migrations to the test database and seeds the fixed test user (`TestClaims.UserIdGuid`). Tests share this database, so create unique values (names, slugs, dates) and scope queries to the data each test creates.
- `FakeCustomKeycloakService` and `FakeKeycloakSessionService` replace the live Keycloak services. `ConfigureServices` switches to memory cache and installs `TestAuthHandler` as the authentication scheme.
- `TestAuthHandler` authenticates requests as `TestClaims.UserIdGuid` by default, honors `X-Test-User-Id: <guid>` to act as another user, and returns no result for `X-Test-Anonymous: true` (so unauthorized endpoints return 401).
- `TestDatabase.CreateAsync` (via `await using var database = await app.CreateDatabaseAsync("prefix", ct);`) creates an isolated, uniquely named database on the fixture's Postgres container and drops it on dispose. Use it for migration-chain tests that apply an older migration, seed legacy rows, then migrate to latest.

## Cancellation tokens

Pass the test cancellation token through async database, HTTP, and test-helper calls to avoid `xUnit1051` warnings: use `TestContext.Current.CancellationToken` or `app.Context.CancellationToken` (many tests expose `private CancellationToken Ct => app.Context.CancellationToken`). Example: `await db.SaveChangesAsync(app.Context.CancellationToken)` and `await app.Client.SendAsync(request, Ct)`.

## Running

Docker is required for the Testcontainers; without Docker the project can build but tests cannot run.

```bash
# Focused integration test class (builds first as a task dependency)
mise run test:api:integration --filter-class <FullyQualifiedClassName>

# Direct dotnet equivalent (after a build)
dotnet test Club.Tests/IntegrationTests/IntegrationTests.csproj --no-build --nologo -- --filter-class <FullyQualifiedClassName>
```

`mise run check:full` runs all integration and isolated browser tests; `mise run check` does not run them. CI runs the full `dotnet test` suite.

## Prior art

- Fixtures and seams: [`Fixtures/AppFixture.cs`](./Fixtures/AppFixture.cs), [`Fixtures/TestDatabase.cs`](./Fixtures/TestDatabase.cs), [`Fixtures/TestAuthHandler.cs`](./Fixtures/TestAuthHandler.cs)
- Endpoint + database assertions: [`Features/Booking/CreateBookingTests.cs`](./Features/Booking/CreateBookingTests.cs)
- Migration chain with `CreateDatabaseAsync`: [`Features/Contracts/UserCreatedMigrationTests.cs`](./Features/Contracts/UserCreatedMigrationTests.cs)
- Fake Keycloak and auth headers: [`Features/Account/AccountCredentialTests.cs`](./Features/Account/AccountCredentialTests.cs)
- Payment and voucher flows: [`Features/Payment/VoucherPaymentTests.cs`](./Features/Payment/VoucherPaymentTests.cs), [`Features/Payment/PaymentResultValidationTests.cs`](./Features/Payment/PaymentResultValidationTests.cs)
- Test data builders in use: [`Features/Wallet/WalletVouchersTests.cs`](./Features/Wallet/WalletVouchersTests.cs), [`Features/Voucher/AdminVoucherManagementTests.cs`](./Features/Voucher/AdminVoucherManagementTests.cs)
