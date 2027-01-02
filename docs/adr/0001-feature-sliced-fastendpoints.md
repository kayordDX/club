# 0001 Feature-sliced FastEndpoints backend layout

- Status: Accepted

## Context

`Club.Api` uses FastEndpoints on .NET 10. Endpoints, request models, DTOs, entities, and authorization rules need predictable locations so generated clients, tests, and contributors find them consistently.

## Decision

- Organize endpoint code by feature and action under `Club.Api/Features/<Feature>/<Action>/Endpoint.cs`, using file-scoped namespaces `Club.Features.<Feature>.<Action>`.
- Keep request models next to the endpoint as `<Feature><Action>Request.cs`. Shared response DTOs live in `Club.Api/DTO/`; EF entities live in `Club.Api/Entities/`.
- Name every endpoint in OpenAPI with `Description(x => x.WithName("<Feature><Action>"))`, and choose the smallest FastEndpoints base type that fits the request/response contract.
- Declare auth explicitly per endpoint: default auth, `AllowAnonymous()`, or `Policies(Constants.Policy.Manager)`. Facility-manager endpoints enforce facility access from the route facility id or `X-Facility-Id` header.
- Return DTOs rather than entities, propagate `CancellationToken` through async database and service calls, and register shared services in `Club.Api/Common/Extensions/`.

## Consequences

- Features stay vertical under `Club.Api/Features/`; endpoint names remain stable for generated clients and route tests.
- Shared response shapes have one home under `Club.Api/DTO/`, while endpoint-local request shapes stay adjacent to their handler.
