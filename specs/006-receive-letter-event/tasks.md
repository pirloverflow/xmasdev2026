---
description: "Implementation tasks for SantaClaus intake through Muflone.Transport.Azure"
---

# Tasks: Receive Children Letter Submission Events

**Input**: [Implementation plan](plan.md)

**Prerequisites**: [Spec](spec.md), [research](research.md), [data model](data-model.md), [inbound contract](contracts/children-letter-submitted.md), and [quickstart](quickstart.md).

**Tests**: Focused Muflone wire/handler contract tests and configuration/architecture checks are required. Live Service Bus and SQL validation remains an operational acceptance step.

**Format**: Tasks use repository-relative paths. `[P]` marks work that can run concurrently after its documented prerequisites. `[US1]` maps work to the single user story.

## Phase 1: Setup

**Purpose**: Adopt the pinned Muflone consumer APIs and preserve the Children publisher contract.

- [X] T001 Record the Muflone consumer retry, dead-letter, lifecycle, startup-permission, and serializer behavior in `specs/006-receive-letter-event/research.md`.

## Phase 2: Foundational

**Purpose**: Configure the opt-in route and keep existing intake routes exclusive.

- [X] T002 Add direct `Muflone`, `Muflone.Transport.Azure`, `Newtonsoft.Json`, and Children Muflone contract references to `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.WebApi/Pirloverflow.SaaS.SantaClaus.WebApi.csproj`; register the fixed-type serializer and Muflone package transport from `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.WebApi/Acl/ChildrenLetterSubmittedIntegrationEventRegistration.cs`.
- [X] T003 Validate the explicit `MufloneServiceBus` mode and required `Enabled`, `ConnectionString`, and `ClientId` settings in `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.Infrastructure/Configuration/SantaClausOptions.cs`; avoid registering a legacy receiver for that mode in `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.Infrastructure/InfrastructureHelper.cs`.

## Phase 3: User Story 1 - Receive a submitted letter (Priority: P1, MVP)

**Goal**: Dispatch the existing Children V3 integration event to SantaClaus intake using Muflone, with safe deserialization and idempotent receipt handling.

**Independent test**: Serialize a real typed Children event with the pinned Muflone serializer, deserialize it through the fixed-type serializer, and verify handler mapping, V3 receipt metadata, ordering, and sanitized failures without Azure SDK calls.

### Implementation

- [X] T004 Implement typed V3 validation, canonical receipt hashes, conflict/failure outcomes, and scoped intake mapping in `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.WebApi/Acl/ChildrenLetterSubmittedIntegrationEventHandler.cs`.
- [X] T005 Implement the Muflone consumer-to-scoped-handler adapter and package consumer readiness in `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.WebApi/Acl/ChildrenLetterSubmittedIntegrationEventConsumer.cs`; register the handler and consumer in `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.WebApi/Program.cs`.
- [X] T006 Preserve registration version and event type in existing receipts, and share canonical registration hashing between Muflone and CloudEvent intake in `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.Infrastructure/Messaging/ChildrenReceiptHashes.cs`, `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.Infrastructure/Messaging/ChildrenCloudEventReader.cs`, and `src/SantaClaus/Pirloverflow.SaaS.SantaClaus.Infrastructure/Persistence/LetterCaseStore.cs`.
- [X] T007 Forward opt-in SantaClaus Muflone configuration and the existing SQL runtime connection in `src/Pirloverflow.SaaS.AppHost/apphost.cs`; update architecture and configuration checks in `tests/SantaClaus/Pirloverflow.SaaS.SantaClaus.ContractTests/ArchitectureTests.cs` and `tests/SantaClaus/Pirloverflow.SaaS.SantaClaus.UnitTests/Configuration/OptionsValidationTests.cs`.

### Tests and validation

- [X] T008 Add fixed-type wire, handler mapping, identity rejection, and safe failure tests in `tests/SantaClaus/Pirloverflow.SaaS.SantaClaus.ContractTests/MufloneIntakeContractTests.cs`.
- [X] T009 Run the WebApi build, contract tests, and SantaClaus unit tests; inspect whether isolated Service Bus and SQL settings are available, and record live acceptance as unverified in `specs/006-receive-letter-event/quickstart.md` if they are unavailable.

## Dependencies & Execution Order

T001 → T002/T003 → T004/T005/T006/T007 → T008 → T009. T004 and T006 share hash behavior and should be validated together. T005 depends on the handler and route configuration.

## Parallel opportunities

- T002 and T003 can run independently after package behavior is recorded.
- T006 and T007 can run independently from handler implementation once T002/T003 are complete.
- T008 follows all implementation tasks; T009 is the final validation checkpoint.

## Implementation Strategy

The MVP is the single P1 route. Keep it disabled unless explicitly selected;
preserve the existing Children-only AppHost default and the legacy Event Hubs
and CloudEvent Service Bus paths. Live broker settlement, SQL receipt replay,
and package lifecycle behavior must be validated in an isolated environment
before production activation.
