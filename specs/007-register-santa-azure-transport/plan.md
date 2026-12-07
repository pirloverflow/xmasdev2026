# Implementation Plan: Register SantaClaus Azure Transport

**Branch**: `feature/santaclaus-manage-integrationevent` | **Date**: 2026-12-07 | **Spec**: [spec.md](./spec.md)

**Input**: Feature 007, `007-register-santa-azure-transport`.

## Summary

Move the direct `Muflone.Transport.Azure` dependency and its service registration from SantaClaus WebApi to SantaClaus Infrastructure. Follow the Children Infrastructure registration pattern without referencing that project. Keep the existing `AddIntegrationEventHandler<ChildrenLetterSubmittedIntegrationEventHandler>()` call and typed handler in WebApi's ACL. This is a relocation of the existing transport, not a second subscriber or a replacement receiver.

## Technical Context

**Language/Version**: C#, .NET SDK 11.0.100, ASP.NET Core WebApi  
**Primary Dependencies**: Centrally pinned `Muflone` 10.2.2 and `Muflone.Transport.Azure` 10.0.0; existing Azure Service Bus subscription  
**Storage**: Existing SantaClaus-owned receipt and replay state in SQL Server 2025 (`dbo`) through EF Core; no persistence changes  
**Testing**: Existing xUnit unit and contract projects; startup registration checks without external connections; isolated broker and SQL acceptance through normal host startup  
**Target Platform**: Existing SantaClaus WebApi, standalone or via the unchanged Aspire AppHost  
**Project Type**: Existing module in the modular SaaS application  
**Performance Goals**: No new throughput target; exactly one active intake path per process  
**Constraints**: Current route selector, keys, credentials, package versions, handler, and legacy routes stay compatible; no new direct Azure SDK receiver  
**Scale/Scope**: One transport registration move and its directly affected dependency graph, tests, and documentation

## Constitution Check

| Gate | Before research | After design |
| --- | --- | --- |
| I–III: Ownership, event-only communication, independent modules | Pass: Children produces and SantaClaus consumes the existing independent shared contract. | Pass: no new cross-module references, calls, business actions, or reads from Children-owned tables. The existing receipt replay behavior remains required. |
| DB-001–007: Persistence and isolation | Pass: no storage change. | Pass: existing SantaClaus DbContext and mappings remain in Infrastructure, schema stays `dbo`, and no migrations or event-history changes are needed. |
| DB-008: Configuration | Pass: existing host-supplied configuration. | Pass: no new keys, embedded secrets, default credentials, or reused Children credentials. |
| DB-009: Verification | Pass: local logic tests need no external services. | Pass: persistence acceptance uses isolated SQL Server 2025 with existing migrations. No in-memory substitute for persistence claims. |

See the [constitution](../../.specify/memory/constitution.md).

## Project Structure

### Documentation (this feature)

- [Research](./research.md)
- [Data model](./data-model.md)
- [Intake startup contract](./contracts/intake-startup.md)
- [Quickstart](./quickstart.md)
- `tasks.md` will be generated separately by `/speckit-tasks`.

### Source Code (repository root)

```text
src/
└── SantaClaus/
    ├── Pirloverflow.SaaS.SantaClaus.Infrastructure/
    │   ├── InfrastructureHelper.cs
    │   └── Pirloverflow.SaaS.SantaClaus.Infrastructure.csproj
    └── Pirloverflow.SaaS.SantaClaus.WebApi/
        ├── Acl/ChildrenLetterSubmittedIntegrationEventRegistration.cs
        └── Pirloverflow.SaaS.SantaClaus.WebApi.csproj
tests/
└── SantaClaus/
    ├── Pirloverflow.SaaS.SantaClaus.ContractTests/
    └── Pirloverflow.SaaS.SantaClaus.UnitTests/
```

**Structure Decision**: The existing `AddSantaClausInfrastructure` entry point selects the route and calls the transport registration once for `MufloneServiceBus`. Move the current pre-registration validation and `AddMufloneTransportAzure` call into that branch. Neither legacy route invokes it. The existing WebApi startup order already calls Infrastructure before the ACL; the ACL keeps the route gate, serializer registration and handler registration, but stops configuring the transport. Keep the WebApi's direct `Muflone` reference for its own code. Move only the direct Azure transport reference and regenerate affected lockfiles.

### Implementation and verification sequence

1. Cover the route matrix with focused registration tests: package-backed registration on valid input, field-specific safe errors on disabled or incomplete input, and no package subscriber for either legacy route. Check direct dependency ownership and preserve current project boundaries.
2. Move the reference and wiring together, keep existing options validation for the host, and check that the actual DI graph resolves the intended subscriber/handler once without opening a connection. Refresh the restore graph and build.
3. Run isolated startup and delivery acceptance, including unchanged replay. The existing intake health check has a legacy-only status dependency; verify it separately rather than treating process startup or registration as readiness. Do not report the route as deployment-ready if the health check or inherited settlement and deserialization guarantees are unverified; this plan does not replace the subscriber to address those issues.
