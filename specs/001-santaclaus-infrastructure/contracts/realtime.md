# Realtime contract

**Hub**: `/hubs/santa-operations`, hosted by SantaClaus.WebApi.
**Client**: one .NET SignalR connection per authorized Blazor Web user circuit.
The browser-to-Web Blazor circuit is a different connection.

## Authentication and authorization

Use the same validated delegated bearer token, tenant, audience, scope and
read-role policy as the HTTP API. The Web server obtains/refreshes the user's
API token via Microsoft.Identity.Web; tokens never become browser storage,
message bodies or logs. Hub connections close on authentication expiry.
Reconnection requires fresh authorization and group subscriptions.

Do not expose a caller-chosen group name. The server derives groups only
after applying the policy and validating the requested letter. Knowing an ID
or being in a SignalR group is not sufficient authorization. The current
single-tenant operational read policy permits authorized staff to read the
synthetic operation dataset; this is not a public child-facing tracking endpoint.

## Client-to-server methods

| Method | Input | Acknowledgment |
|--------|-------|----------------|
| `SubscribeOperations` | None | `{ subscribed: true }` after joining the authorized list group. |
| `SubscribeLetter` | `letterId: Guid` | `{ letterId, subscribed: true }` after policy/existence check and joining. |
| `UnsubscribeLetter` | `letterId: Guid` | `{ letterId, subscribed: false }`; safe when already absent. |

No hub method changes a wish, decides approval, injects a progress fact or
publishes operational messages. Mutations use the versioned HTTP commands.
Authentication failures and invalid/unknown requests produce explicit safe
errors, not an acknowledgment shaped like success.

## Server-to-client messages

| Name | Payload | Meaning |
|------|---------|---------|
| `LetterChanged` | `{ letterId, caseVersion }` | A committed version exists; re-read if newer than the displayed version. |
| `OperationsChanged` | `{ letterId }` | Re-read the current list/summary; not a global event cursor. |

These are invalidation hints, not state deltas or durable acknowledgments.
They carry no original text, child details, evaluation result, reason or token.
An event can reach both groups; duplicate hints are harmless.

## Snapshot/reconnect protocol

1. Register message handlers before opening the connection. Maintain a
   disconnected/stale UI indicator until initial synchronization completes.
2. Explicitly retry initial connection failures; `WithAutomaticReconnect`
   alone does not do this.
3. Subscribe and await acknowledgment. Buffer/coalesce hints while fetching
   the HTTP snapshot, whose case version and data share a consistent read.
4. Install a response only if its version is not older than the displayed
   one. Discard buffered versions <= installed version.
5. If any hint is newer, fetch again; do not apply `version+1` as a delta
   because hints do not contain state. Keep fetching until no known newer
   committed version is outstanding.
6. On reconnect or manual restart after `Closed`, re-subscribe and repeat.
   Do not assume group membership or short stateful-reconnect buffers survive.
7. Every 15 seconds while visible, and on circuit resume, reconcile the
   current case version/current list. This covers a lost final hint with
   no later notification. If content differs, fetch the complete snapshot.
8. For lists, a hint during a fetch marks the list dirty and triggers a
   subsequent fetch; the periodic refresh protects against a missing hint.
9. Dispose handlers and the connection with the circuit. Authorization loss
   removes the data subscription and requires sign-in; never share another
   circuit's token to reconnect.

## Publication and scale boundary

Create a UI-hint outbox row atomically with the committed visible change.
Dispatch only after commit; rolled-back commands cannot become visible hints.
The UI-hint dispatch bookkeeping does not generate another UI change.

The initial topology has one WebApi process and one Web process. No Redis,
third-party SQL backplane or Azure SignalR resource is added. Do not claim
global push fan-out across replicas. A future scale-out decision must provide
that facility while retaining snapshot reconciliation as the correctness path.

## Acceptance probes

- Change a case between subscribe acknowledgment and snapshot completion:
  no missing final state.
- Lose the last hint, with no later activity: periodic reconciliation finds
  the committed version.
- Reconnect with a new connection ID: groups are rejoined and snapshot loaded.
- Deliver duplicate/reversed hints or an older concurrent HTTP response:
  displayed state never regresses.
- Deny a role, expire a token, or request an unauthorized subscription:
  no reserved data or successful fake subscription.
