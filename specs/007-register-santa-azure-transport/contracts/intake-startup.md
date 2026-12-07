# Contract: SantaClaus Intake Startup

No new HTTP endpoint or message format. Children continues publishing the
existing `ChildrenLetterSubmittedIntegrationEvent`; SantaClaus consumes it
through the existing WebApi ACL handler. The consumer uses its own credential
and client ID on the existing event topic.

| Effective WebApi setting | Rule when using Muflone intake |
| --- | --- |
| `SantaClaus:Intake:Transport` | `MufloneServiceBus` selects this route. |
| `Muflone:ServiceBus:Enabled` | Must be `true`. |
| `Muflone:ServiceBus:ConnectionString` | Required and nonblank; supplied via protected configuration. |
| `Muflone:ServiceBus:ClientId` | Required and nonblank; SantaClaus owns the identity. |

- Valid selection registers one Muflone transport and the existing typed handler.
- Missing, blank, or disabled settings prevent startup and identify the invalid key without exposing values. No legacy receiver takes over.
- `EventHubs` (the default) and `ServiceBus` retain their current settings and receivers without requiring a Muflone connection or client ID. An enabled Muflone flag on either legacy route remains invalid.
- AppHost mappings and startup gating are unchanged. This contract describes the effective WebApi settings, not additional AppHost parameters.
