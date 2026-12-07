---
description: "Implementation tasks for SantaClaus Azure transport registration"
---

# Tasks: Register SantaClaus Azure Transport

**Input**: [Plan](./plan.md), [specification](./spec.md), [research](./research.md), [data model](./data-model.md), [startup contract](./contracts/intake-startup.md), and [quickstart](./quickstart.md).

**Tests**: Follow the plan's test-first sequence for registration and dependency ownership. Validate live delivery separately from local checks.

**Format**: `[ID] [P?] [Story?] Description`. `[P]` marks tasks that can run together after their prerequisites. Paths in task descriptions are repository-relative.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Confirm the existing package and project setup; no new project is needed.

- [X] T001 Verify the existing `Muflone` and `Muflone.Transport.Azure` pins in `src/Directory.Packages.props` and the lockfile policy in `src/Directory.Build.props`; keep the pins and policy unchanged.

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Establish a regression baseline before touching the composition root.

- [X] T002 Build the existing WebApi and run the current SantaClaus unit and contract checks using `specs/007-register-santa-azure-transport/quickstart.md`; distinguish baseline failures from failures introduced by the transport move.

**Checkpoint**: The package graph and local verification baseline are known. No schema, AppHost, or publisher changes are needed.

## Phase 3: User Story 1 - Start submitted-letter intake with SantaClaus (Priority: P1) MVP

**Goal**: Register one Muflone subscriber when the route is enabled, fail startup on incomplete configuration, and preserve both legacy routes.

**Independent Test**: Start SantaClaus normally against isolated Service Bus and SQL Server 2025. Publish one synthetic letter with the existing Children publisher, observe one matching receipt from one active subscriber, and replay the unchanged event without creating another receipt. Verify invalid and legacy configurations separately.

### Tests for User Story 1

- [X] T003 [P] [US1] Add connection-free startup registration coverage in `tests/SantaClaus/Pirloverflow.SaaS.SantaClaus.ContractTests/MufloneIntakeContractTests.cs`: compose Infrastructure then ACL; assert one package-backed subscriber registration and one typed handler for valid settings; reject disabled, missing, empty, and whitespace-only required settings before registering any receiver, naming the bad key without echoing credentials; verify each legacy route registers only its existing receiver with Muflone settings absent. Run the new coverage against the baseline first and confirm it detects the misplaced validation or registration.
- [X] T004 [P] [US1] Add a dependency ownership regression check in `tests/SantaClaus/Pirloverflow.SaaS.SantaClaus.ContractTests/ArchitectureTests.cs`: only SantaClaus Infrastructure, not SantaClaus WebApi, directly references `Muflone.Transport.Azure`; keep the existing module-reference guard and verify the new check fails before the move.

### Implementation for User Story 1

- [X] T005 [US1] Move the direct `Muflone.Transport.Azure` reference from `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.WebApi/Pirloverflow.SaaS.SantaClaus.WebApi.csproj` to `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.Infrastructure/Pirloverflow.SaaS.SantaClaus.Infrastructure.csproj`. In `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.Infrastructure/InfrastructureHelper.cs`, validate `Muflone:ServiceBus:Enabled=true` and nonblank `Muflone:ServiceBus:ConnectionString` and `Muflone:ServiceBus:ClientId` before registering the package once for `MufloneServiceBus`. Preserve legacy routing and host options validation. In `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.WebApi/Acl/ChildrenLetterSubmittedIntegrationEventRegistration.cs`, remove only the moved validation and transport call; keep its route gate, serializer and typed handler registrations, and the WebApi's direct `Muflone` reference.
- [X] T006 [US1] Restore the changed dependency graph from `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.Infrastructure/Pirloverflow.SaaS.SantaClaus.Infrastructure.csproj` and `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.WebApi/Pirloverflow.SaaS.SantaClaus.WebApi.csproj`; regenerate their `packages.lock.json` files and any affected downstream lockfiles without unrelated package upgrades.
- [X] T007 [US1] Rerun the build and local unit and contract checks from `specs/007-register-santa-azure-transport/quickstart.md`. Verify the intended handler and package registration resolve without starting a connection. Confirm FR-001 wiring, FR-002 fail-fast behavior, and FR-003 legacy route isolation.

**Checkpoint**: Local checks verify the project and DI graph. Hosted receipt and readiness still require the isolated checks below.

## Phase 4: Polish & Cross-Cutting Concerns

**Purpose**: Update operator guidance and verify the actual hosted intake.

- [X] T008 [P] Update `specs/006-receive-letter-event/quickstart.md` to describe Infrastructure transport ownership and the existing WebApi ACL registration; link to the current startup contract and remove any attribution of current hosted behavior to the former consumer adapter. Preserve the AppHost startup instructions.
- [X] T009 [P] Check for isolated runtime configuration and run the checks in `specs/007-register-santa-azure-transport/quickstart.md` if resources are provisioned; otherwise record acceptance as not run, keep live scenarios unverified, and make no deployment-readiness claim. No Service Bus or SQL configuration was present, so no live acceptance was attempted.

## Dependencies & Execution Order

### Phase Dependencies

Setup (T001) → Foundational (T002) → US1 (T003 and T004, then T005 → T006 → T007) → Polish (T008 and T009).

### User Story Dependencies

US1 is the only story and depends only on Setup and Foundational. No new entity, migration, endpoint, publisher change, or AppHost topology change is required.

### Parallel Opportunities

T003 and T004 touch different test files and can be authored together after T002. T008 and T009 can proceed together after T007: the live run uses the feature 007 quickstart, not the older quickstart being edited by T008.

## Parallel Example: User Story 1

- One contributor implements the connection-free route matrix in `tests/SantaClaus/Pirloverflow.SaaS.SantaClaus.ContractTests/MufloneIntakeContractTests.cs` (T003).
- Another implements the direct-reference ownership guard in `tests/SantaClaus/Pirloverflow.SaaS.SantaClaus.ContractTests/ArchitectureTests.cs` (T004).
- Confirm both detect the old ownership before starting the move.

## Implementation Strategy

### MVP First (User Story 1 Only)

Complete T001–T007 as one registration move. Use T009 to validate US1 through normal startup and actual delivery before claiming the MVP is operational.

### Incremental Delivery

First establish the local regression checks, then move and verify the dependency and service registration together. Finish with documentation and isolated live validation; if live validation is blocked, report the blocker separately.
