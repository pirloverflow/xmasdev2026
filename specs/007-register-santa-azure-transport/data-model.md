# Data Model: SantaClaus Azure Transport Registration

This change adds no entities, fields, relationships, or state transitions.
The existing contract carries the submitted-letter identity, submission time,
original text, and ordered wishes. SantaClaus owns the resulting receipt and
its replay checks. See the [existing receipt model](../006-receive-letter-event/data-model.md).

Transport selection and subscriber identity are deployment settings, not
stored business data. Their validation is specified in the
[intake startup contract](./contracts/intake-startup.md).
