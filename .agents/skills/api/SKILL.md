---
name: api
description: Use this skill for API and backend work in the Club project. Apply it when creating, editing, reviewing, or debugging FastEndpoints code under `Club.Api/Features/`, and whenever a request mentions the API, backend, endpoints, DTOs, EF, or client generation.
---

# API Skill

Use this skill for Club API and backend work. For changes spanning API and client, start with [`feature`](../feature/SKILL.md).

Reach for it when the task mentions any of the following:

- API
- backend
- endpoint
- FastEndpoints
- DTO
- EF / Entity Framework
- OpenAPI / Swagger / Scalar
- generated client / `mise run api:generate` (`pnpm api`)

## What This Project Uses

- Backend framework: FastEndpoints on .NET 10
- API code location: `Club.Api/Features/`
- Shared DTO location: `Club.Api/DTO/`
- Entities: `Club.Api/Entities/`
- EF configuration: `Club.Api/Data/Config/`
- Service registration: `Club.Api/Common/Extensions/`
- Dev API docs: `<API URL from aspire describe>/scalar/v1` (port 5000 is not guaranteed, especially with `--isolated`)

## Core Rules

- Keep API work feature-based under `Club.Api/Features/`
- Use file-scoped namespaces (`Club.Features.[Feature].[Action]`)
- Name endpoint files `Endpoint.cs`
- Put request models next to the endpoint in the same action folder
- Keep shared DTOs in `Club.Api/DTO/` unless there is a clear local-only reason not to
- Pass `CancellationToken` through async database and service calls
- Add `Description(x => x.WithName("FeatureAction"))` in `Configure()`
- Use SvelteKit remote functions for browser data access; they wrap generated server transports. Regenerate transports, shared types, Zod schemas, and remote functions after API changes.

For booking DTO and facility/outlet lookup facts, see [the project reference](../../../docs/agent-project-reference.md#conventions-and-domain-facts).

## Scaffolding a New Endpoint

From the repository root:

```bash
mise run new:endpoint -- <Feature> <Action>
```

Feature and Action must be PascalCase identifiers. The task refuses to overwrite existing endpoint folders or test files and creates:

```text
Club.Api/Features/<Feature>/<Action>/Endpoint.cs
Club.Api/Features/<Feature>/<Action>/<Feature><Action>Request.cs
Club.Tests/IntegrationTests/Features/<Feature>/<Feature><Action>Tests.cs
```

The generated endpoint compiles with a placeholder `Get("/<feature-kebab>/<action-kebab>")` route, `WithName("<Feature><Action>")`, default authentication, and clear TODOs for route/verb/auth/handler/response. The generated test is a compiling placeholder smoke test in namespace `IntegrationTests.Features.<Feature>` (matching an existing test folder's namespace when present; otherwise pluralized, e.g. `Vouchers`, when `<Feature>` matches an entity name to avoid shadowing `Club.Entities.<Feature>`). Replace the placeholders and add a `Validator<TRequest>` only when request-shape validation is needed.

## Adding a New Endpoint (Quick Start)

One feature/action = one folder. Copy this end-to-end workflow:

1. **Scaffold or create the folder structure:** run `mise run new:endpoint -- <Feature> <Action>` (or `mkdir -p Club.Api/Features/{FeatureName}/{ActionName}`).
2. **Complete `Endpoint.cs`** using the template below.
3. **Add request properties** to `<Feature><Action>Request.cs`; add a `<Feature><Action>Validator.cs` (or inline `Validator`) when request-shape validation is needed.
4. **Reuse or add a response DTO** under `Club.Api/DTO/` (or a clear endpoint-local response type).
5. **Register services** if needed in `Club.Api/Common/Extensions/`.
6. **Build:** `dotnet build Club.Api/Club.Api.csproj` (or `mise run check:api`).
7. **Regenerate the frontend clients** (needs the API running): follow [API Client Generation](#api-client-generation).
8. **Update frontend usage**: types from `#lib/api/generated/`, browser calls via `#lib/api/remote/*.remote.ts`.

> Integration tests live in `Club.Tests/IntegrationTests/Features/` (xUnit + FastEndpoints.Testing). Target a single class: `mise run test:api:integration --filter-class <FullyQualifiedClassName>`

## Folder Pattern

Use this structure for new endpoints:

```text
Club.Api/Features/
└── FeatureName/
    └── ActionName/
        ├── Endpoint.cs
        ├── FeatureActionRequest.cs
        └── FeatureActionValidator.cs   # only when request-shape validation is needed
```

Examples:

```text
Club.Api/Features/Outlet/Get/Endpoint.cs
Club.Api/Features/Outlet/Get/OutletGetRequest.cs
Club.Api/Features/Account/Login/Endpoint.cs
Club.Api/Features/Slot/Edit/SlotEditRequest.cs
```

## Naming Conventions

- Feature folder: domain name, PascalCase
- Action folder: `Get`, `GetAll`, `Add`, `Edit`, `Delete`, or a clear action name like `Login`
- Endpoint class file: always `Endpoint.cs`
- Request DTO: `[Feature][Action]Request`
- OpenAPI name: `[Feature][Action]`

Examples:

- `Features/Outlet/Get/` -> `OutletGetRequest` -> `WithName("OutletGet")`
- `Features/Outlet/GetAll/` -> `OutletGetAllRequest` -> `WithName("OutletGetAll")`
- `Features/Account/Login/` -> `LoginRequest` or `AccountLoginRequest` based on local conventions

## Endpoint Types

Choose the smallest FastEndpoints base type that fits:

- `Endpoint<TRequest, TResponse>` - request + typed response
- `Endpoint<TRequest>` - request only
- `EndpointWithoutRequest<TResponse>` - no request, typed response
- `EndpointWithoutRequest` - no request, no response body

## Minimum Endpoint Template

```csharp
using Club.Data;
using Club.DTO;
using Microsoft.EntityFrameworkCore;

namespace Club.Features.Outlet.Get;

public class Endpoint(AppDbContext db) : Endpoint<OutletGetRequest, OutletDTO>
{
    public override void Configure()
    {
        Get("/outlet/{slug}");
        Description(x => x.WithName("OutletGet"));
        AllowAnonymous();
    }

    public override async Task HandleAsync(OutletGetRequest req, CancellationToken ct)
    {
        var result = await db.Outlet.ProjectToDto().FirstOrDefaultAsync(x => x.Slug == req.Slug, ct);

        if (result == null)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        await Send.OkAsync(result, ct);
    }
}
```

## Request DTO Template

```csharp
namespace Club.Features.Outlet.Get;

public class OutletGetRequest
{
    public required string Slug { get; set; }
}
```

## Validation

Use validation for **request shape** and reserve handler errors for **domain/business rules** that depend on loaded state or database queries.

- **Request shape (`Validator<TRequest>`):** add `public class <Feature><Action>Validator : Validator<TRequest>` next to the request (or a short inline `Validator : Validator<TRequest>` in the request file, as in `Slot/GetAll`). FastEndpoints runs it automatically before `HandleAsync`, returns a consistent 400 validation response, and includes the rules in OpenAPI. Use it for required fields, lengths, ranges, enum validity, and child collections.
- **Domain/business errors:** inside `HandleAsync`, use `AddError("...")` or `AddError(r => r.Field, "...")` followed by `await Send.ErrorsAsync(statusCode, ct)` (400/404/409/etc.), returning immediately. Do not use a validator for checks that need EF queries, clash checks, or authorization-scoped lookups.
- **Conditional validation caveat:** OpenAPI generation can infer conditional FluentValidation property rules (`NotNull`, percentage bounds, etc.) as unconditional requirements. Use `RuleFor(x => x).Custom(...)` with field-specific `AddFailure(...)` for cross-field conditions (see `AdminVoucherCreateValidator`), keep unconditional property rules for schema generation, and verify nullable/alternative variants remain accepted. Check generated body schemas before implementing forms.

## Auth, Current User, and Facility Scope

- **Private endpoints are authenticated by default.** Do not add auth overrides for normal authenticated endpoints. Add `AllowAnonymous()` only when the endpoint must be public (for example public outlet/slot browsing or provider callbacks).
- **Facility-manager endpoints:** declare `Policies(Constants.Policy.Manager)` in `Configure()` (`Constants` is `Club.Constants`, not `Club.Common.Constants`) and include the facility in the route (`{FacilityId}`, e.g. `/admin/facility/{FacilityId}/...`). The facility role authorization handler resolves the facility from the route facility id or the `X-Facility-Id` header via `CurrentFacilityAccessor`; mismatched route/header values fail authorization. Handler queries must still scope to the route-bound `req.FacilityId`. Do not let a body field override the authorized route facility.
- **Current user id:** in handlers, use the nullable `Helpers.GetCurrentUserId(HttpContext)` and guard explicitly:

  ```csharp
  var userId = Helpers.GetCurrentUserId(HttpContext);
  if (!userId.HasValue)
  {
      await Send.UnauthorizedAsync(ct);
      return;
  }
  ```

  Use the same nullable check for optional-auth endpoints (e.g. anonymous browsing with extra behavior when signed in). `Helpers.GetUserId(HttpContext)` throws `ValidationFailureException`, so prefer the nullable helper plus an explicit 401 in handlers rather than letting authentication failures become validation errors.
- **Facility checks outside the manager policy:** if a non-policy endpoint needs to know manager status for a facility, query `db.UserRoles` for the current user, facility id, and `Constants.Policy.Manager.ToUpperInvariant()` normalized role name (see `Slot/GetContracts`), or inject `ICurrentFacilityAccessor` for header/route resolution. Keep these checks facility-scoped.

## DTOs and Projections

- **Requests** live beside the endpoint as `<Feature><Action>Request.cs` and use namespace `Club.Features.<Feature>.<Action>`.
- **Shared response DTOs** live in `Club.Api/DTO/` under namespace `Club.DTO`, named `<Thing>DTO` (`OutletDTO`, `AdminVoucherDTO`, `BookingPaymentDTO`). Reuse or extend an existing DTO before creating a near duplicate.
- **Endpoint-local response shapes** are acceptable when a response is genuinely specific to one slice (for example `Club.Api/Features/Slot/GetAll/SlotGetAllResponse.cs` or `AdminSlotGetAllResponse.cs`); keep them next to the endpoint in the slice namespace. Responses that only add a couple of fields can use records/classes like `BookingCreateResponse`, `CheckoutResponse`, or `FacilityPaymentMethodsResponse`.
- **Never return EF entities** from endpoints. Use a reusable Mapperly projection (`ProjectToDto()` in `Club.Api/DTO/Mapper.cs`) for frequently reused query shapes (Outlet, Booking, Facility), or project manually with `.Select(x => new ...)` / construct a DTO when the shape is slice-specific.
- Keep DTOs free of EF navigation cycles and sensitive fields; expose only what the client needs.

## Configure Checklist

Every endpoint should make these decisions explicitly:

- HTTP verb and route (`Get`, `Post`, `Put`, `Patch`, `Delete`)
- OpenAPI name with `Description(...WithName(...))`
- Auth mode: default auth (private), `AllowAnonymous()` (public), or `Policies(Constants.Policy.Manager)` (facility manager)
- Facility scope/route parameter when manager-authorized
- File upload support if needed

Example:

```csharp
public override void Configure()
{
    Post("/admin/facility/{FacilityId}/voucher");
    Description(x => x.WithName("AdminVoucherCreate"));
    Policies(Constants.Policy.Manager);
}
```

## Response Guidelines

Use the right send method for the job:

```csharp
await Send.OkAsync(data, ct);                       // 200
await Send.CreatedAtAsync<Endpoint>(id, data, ct); // 201
await Send.NoContentAsync(ct);                     // 204
await Send.BadRequestAsync(ct);                    // 400
await Send.NotFoundAsync(ct);                      // 404
await Send.ConflictAsync(ct);                      // 409
```

For validation/domain failures use `AddError(...)` + `await Send.ErrorsAsync(status, ct)` so clients receive structured errors.

## API Client Generation

After changing endpoints or response shapes, first inspect/reuse the running Aspire stack with `aspire describe --non-interactive`. Rebuild a changed API using `aspire resource api rebuild --non-interactive`, then `aspire wait api --non-interactive`.

Run generation from the repository root:

```bash
mise run api:generate
```

From `client/`, the same pipeline is available as `pnpm api` (or `pnpm api:generate`). The driver (`client/scripts/generate-api.mjs`) resolves the API base URL in this order:

1. `API_BASE_URL` environment variable
2. The `api` resource endpoint from `aspire describe api --format Json --non-interactive`
3. `http://localhost:5000`

It fetches `<base>/openapi/v1.json`, writes a temporary file, and validates that the response is non-empty valid JSON with at least one path operation. Only then does it atomically replace `client/swagger.json` and run `api:orval`, `api:remote` (`client/scripts/gen-remote.mjs`), and `format`. A failed HTTP, network, or validation attempt exits non-zero, leaves the existing `client/swagger.json` untouched, and prints the attempted URL(s) plus how to reuse or start Aspire.

For an explicit API URL:

```bash
API_BASE_URL="<api HTTP URL from aspire describe>" mise run api:generate
```

`pnpm api:swagger` fetches and validates only `swagger.json`; `pnpm api:orval`, `pnpm api:remote`, and `pnpm api:check` remain available as individual steps. `pnpm api:check` (also `mise run api:check`) regenerates from the checked-in `swagger.json` and compares the outputs without leaving worktree changes; CI runs it to catch generated-client drift. Do not regenerate from an empty/failed fetch. Orval emits shared types in `src/lib/api/generated/` (`#lib/api/generated/`), server transports in `src/lib/server/api/generated/`, and server-only Zod schemas in `src/lib/server/api/schemas/`; `api:remote` emits the browser-facing SvelteKit remote functions in `src/lib/api/remote/*.remote.ts`.

Check generated body schemas before implementing forms: conditional FluentValidation property rules (`NotNull`, percentage bounds, etc.) can be inferred as **unconditional** OpenAPI requirements. Use `RuleFor(x => x).Custom(...)` with field-specific `AddFailure(...)` for cross-field conditions, retain unconditional property rules for schema generation, and verify nullable fields and alternative variants remain accepted.

## Testing and Verification

Use one or more of these checks:

- Build backend project
- Run focused backend integration test(s)
- Open Scalar at the discovered API URL + `/scalar/v1`
- Regenerate frontend client and verify it succeeds cleanly

Integration test conventions:

- Use `[Collection("AppFixture collection")]` and primary constructor `(AppFixture app)`.
- Pass `app.Context.CancellationToken` (or `TestContext.Current.CancellationToken`) to async DB/HTTP/test-helper calls to avoid `xUnit1051` warnings.
- Use `IntegrationTests.Fixtures.TestData` builders for common entity graphs (`User`, `Outlet`, `Facility`, `Slot`, `Contract`, `Voucher`, `WalletGrant`, `CreateFacilityAsync`, `AssignManagerRoleAsync`, etc.) so names/slugs/ids stay unique; add small builders instead of copy-pasting graphs.
- Avoid naming a test namespace after a singular entity (`IntegrationTests.Features.Voucher` shadows `Club.Entities.Voucher` in sibling namespaces); use plural names like `Features.Vouchers`. The scaffold pluralizes matching entity names automatically.

Useful commands:

```bash
mise run new:endpoint -- <Feature> <Action>
mise run efadd -- <Name>
mise run check:api
mise run test:api:integration --filter-class <FullyQualifiedClassName>
mise run test:api:integration
mise run api:generate
mise run api:check
```

## Common Pitfalls

- Forgetting `Description(x => x.WithName(...))`
- Putting endpoints outside `Features/`
- Naming the endpoint file something other than `Endpoint.cs`
- Returning entities when a DTO should be returned
- Skipping `CancellationToken`
- Changing the API without regenerating the frontend client
- Packing too much business logic into the endpoint instead of a service (or shared feature helper)
- Adding `AllowAnonymous()` to a private endpoint, or forgetting `Policies(Constants.Policy.Manager)` on an admin facility endpoint
- Trusting a body `FacilityId` instead of the route-bound facility id for manager-scoped actions
- Naming a test namespace after an entity (`IntegrationTests.Features.Voucher` shadows `Club.Entities.Voucher` in sibling namespaces); use `Features.Vouchers` instead
- Supplying numeric `InlineData` to nullable `decimal` parameters; use typed `MemberData`/`TheoryData` to avoid reflection conversion failures

## Quick Examples

Anonymous endpoint:

```csharp
public override void Configure()
{
    Get("/public");
    Description(x => x.WithName("PublicGet"));
    AllowAnonymous();
}
```

Manager-only facility endpoint:

```csharp
using Club.Data;

namespace Club.Features.Admin.Voucher.GetAll;

public class Endpoint(AppDbContext db) : Endpoint<AdminVoucherGetAllRequest, List<AdminVoucherDTO>>
{
    public override void Configure()
    {
        Get("/admin/facility/{FacilityId}/voucher");
        Description(x => x.WithName("AdminVoucherGetAll"));
        Policies(Constants.Policy.Manager);
    }

    // HandleAsync queries are scoped to req.FacilityId.
}
```

No-request authenticated endpoint:

```csharp
namespace Club.Features.Account.Me;

public class Endpoint(AppDbContext db) : EndpointWithoutRequest<UserDTO?>
{
    public override void Configure()
    {
        Get("/account/me");
        Description(x => x.WithName("AccountMe"));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var userId = Helpers.GetCurrentUserId(HttpContext);
        if (!userId.HasValue)
        {
            await Send.UnauthorizedAsync(ct);
            return;
        }

        await Send.OkAsync(await Data.Get(userId.Value, db, ct), ct);
    }
}
```

## When To Escalate Checks

If a task changes routes, contracts, auth, DTO shapes, or serialization behavior, also verify:

- OpenAPI output still generates cleanly
- Frontend generated client still builds
- Existing endpoint names remain stable unless a breaking change is intentional

## References

- FastEndpoints docs: `https://fast-endpoints.com/`
- Repo API docs in dev: discovered API URL + `/scalar/v1`
- Cross-layer workflow: [`feature`](../feature/SKILL.md)
