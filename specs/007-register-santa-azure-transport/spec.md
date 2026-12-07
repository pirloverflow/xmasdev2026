# Feature Specification: Register SantaClaus Azure Transport

**Feature Branch**: `feature/santaclaus-manage-integrationevent` (existing branch)

**Created**: 2026-12-07

**Status**: Draft

**Input**: Register `Muflone.Transport.Azure` in SantaClaus Infrastructure, following the Children Infrastructure precedent. Keep `ChildrenLetterSubmittedIntegrationEventHandler` registered in the SantaClaus WebApi anti-corruption layer.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Start submitted-letter intake with SantaClaus (Priority: P1)

As an operator, I want SantaClaus to start listening for submitted letters when I enable and configure that intake route, so Santa can receive letters without a separate setup step.

**Why this priority**: The existing handler cannot receive letters through the configured route unless startup connects it to the messaging service.

**Independent Test**: Start SantaClaus against an isolated messaging service with the existing route configured. Deliver one valid synthetic submitted letter through the unchanged Children publisher and verify that SantaClaus records one receipt without manually invoking the handler.

**Acceptance Scenarios**:

1. **Given** the submitted-letter route is selected, enabled, and fully configured, **When** SantaClaus starts normally and Children publishes a valid letter, **Then** it activates one subscriber for that route and the existing intake records the letter.
2. **Given** that route is explicitly selected, **When** it is disabled or its connection details or subscriber identity are missing, **Then** startup fails with an actionable error that does not reveal credentials, and does not fall back to another receiver.
3. **Given** a different existing intake route is selected and configured, **When** SantaClaus starts, **Then** that route still receives letters without activating the submitted-letter subscriber or requiring its connection settings.

### Edge Cases

- Missing, empty, and whitespace-only connection details or subscriber identities are invalid when the route is selected.
- SantaClaus must not depend on the Children publisher's credentials or a direct reference to the Children implementation.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: SantaClaus MUST activate exactly one subscriber for the selected and enabled submitted-letter route during normal startup, and use the existing handler to pass events to its intake. (Scenario 1)
- **FR-002**: An explicitly selected but disabled or incomplete submitted-letter route MUST prevent startup and identify the configuration problem without exposing credentials or activating another receiver. (Scenario 2)
- **FR-003**: Other configured intake routes MUST remain available without activating the submitted-letter subscriber or requiring its connection settings. (Scenario 3)

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In one isolated, normally started SantaClaus instance, one valid synthetic letter sent by the unchanged Children publisher produces exactly one receipt without manual intervention.
- **SC-002**: All three invalid configuration cases (disabled route, missing connection details, missing subscriber identity) fail startup, report an actionable error without credentials, and activate no fallback receiver.
- **SC-003**: Both existing alternative intake routes pass a startup and receipt check with the new subscriber inactive and its connection settings absent.

## Assumptions

- The existing published event, handler, receipt workflow, and protected per-module settings are reused. No publisher, event contract, storage, or AppHost topology changes are in scope.
- “Azure.Transport.Azure” refers to the package used by Children, `Muflone.Transport.Azure`. The project ownership and handler location in **Input** are explicit planning constraints, not new business behavior.
