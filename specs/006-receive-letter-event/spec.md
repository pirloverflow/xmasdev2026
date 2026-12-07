# Feature Specification: Receive Children Letter Submission Events

**Feature Branch**: `feature/santaclaus-manage-integrationevent`

**Created**: 2026-12-07

**Status**: Draft

**Input**: Children already publishes `ChildrenLetterSubmittedIntegrationEvent`. SantaClaus must receive it. Requested planning constraints: put `ChildrenLetterSubmittedIntegrationEventHandler` in the `Acl` folder of `Pirloverflow.SaaS.SantaClaus.WebApi`, implement the `IntegrationEventHandlerAsync` contract from `Muflone.Core`, and register the handler with the host's dependency injection.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Receive a submitted letter (Priority: P1)

As Santa Claus, I want letters submitted through Children to arrive in my own intake workflow so they are ready for me to read without retrieving them from Children.

**Why this priority**: Receiving the letter is the handoff between Children owning submission and SantaClaus owning what happens next.

**Independent Test**: Start SantaClaus normally with the submitted-letter route configured. Deliver an event produced by Children for a synthetic letter with multiple wishes and verify the resulting SantaClaus receipt without looking up the letter in Children.

**Acceptance Scenarios**:

1. **Given** SantaClaus is configured for the submitted-letter route, **When** it starts through its normal startup path and Children delivers a valid submission event, **Then** the event reaches SantaClaus letter intake without manually invoking the receiver, and delivery is confirmed only after the receipt is recorded.
2. **Given** a submitted-letter event contains the original letter and multiple wishes, **When** SantaClaus records the receipt, **Then** it preserves the letter and submission identities, submission time, original text, and wish identities, order, and original wording using only information from the event.
3. **Given** a letter was received, **When** the same submission event is redelivered unchanged, **Then** SantaClaus confirms receipt without creating another letter or changing the original.
4. **Given** an event is malformed, unsupported, or conflicts with an existing receipt, **When** it reaches the submission route, **Then** it is isolated from normal intake, the reason is observable without exposing personal data, and no letter is created or overwritten.
5. **Given** a valid submission reaches SantaClaus while intake is temporarily unavailable, **When** SantaClaus cannot record the receipt, **Then** it does not report success, and a later delivery after recovery can record the letter once.

### Edge Cases

- Delivery can recur if the receipt was recorded but delivery confirmation did not take effect; it must not create a second receipt.
- Reusing an event or letter identity with different submission contents is a conflict, not an update or an unchanged replay.
- A wish may omit its quantity wording; the receipt preserves its absence rather than inventing a quantity.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: SantaClaus MUST accept the existing submitted-letter event published by Children through the configured route as part of normal host startup, without a separate manual activation step or a change to what Children publishes. (Scenario 1)
- **FR-002**: SantaClaus MUST pass valid submissions to its existing letter intake using the event alone. Children retains submission ownership, and SantaClaus MUST NOT call Children or access Children-owned records to complete intake. (Scenarios 1-2)
- **FR-003**: SantaClaus MUST preserve the event and letter identities, submission time, original letter text, and the identity, ordering, and original wording of wishes, including quantity wording when present. (Scenario 2)
- **FR-004**: SantaClaus MUST confirm successful delivery only after intake records a receipt or recognizes an unchanged replay. Repeated delivery MUST NOT create duplicate letters or trigger gift production. Temporary intake failures MUST remain eligible for redelivery. (Scenarios 1, 3, and 5)
- **FR-005**: SantaClaus MUST keep malformed, unsupported, or conflicting submissions out of normal intake; it MUST make the failure reason observable without disclosing child contact details, letter text, or wish contents. (Scenario 4)

### Key Entities

- **Submitted-letter event**: The independent record of a Children submission, carrying the event and letter identities, submission time, child reference and contact details, original letter text, and ordered wishes.
- **SantaClaus receipt**: The SantaClaus-owned record that links a received letter to its source event for reading and duplicate detection.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In an acceptance run with 10 distinct valid submissions delivered to a healthy SantaClaus intake, all 10 produce exactly one receipt each without manual intervention.
- **SC-002**: When each of those 10 submissions is redelivered unchanged, the receipt count remains 10 and the original records remain unchanged.
- **SC-003**: A reviewer can match the original letter text and every wish, in order, to the submitted event in all 10 receipts, with no missing or substituted wording.
- **SC-004**: Acceptance checks for malformed, unsupported, and conflicting submissions produce zero new or altered receipts and an observable reason for each rejection. A temporary intake failure followed by redelivery after recovery produces exactly one receipt and no premature confirmation.

## Assumptions

- The existing Children publisher and its independent event contract are dependencies. Acceptance starts with events delivered to the configured SantaClaus route; this feature does not change Children publication or recovery guarantees.
- The existing SantaClaus intake and its receipt checks are reused. This feature adds no new schema, reading interface, or gift-production workflow and does not change unrelated messaging routes.
