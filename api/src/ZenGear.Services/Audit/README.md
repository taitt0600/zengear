# Audit

## Purpose

The history that every area leaves behind without writing it itself: the field-level changes of `audit_logs`
(R-AUD-01, DEC-086), the activity log of staff accounts and the system in `activity_events` (R-SEC-17, DEC-134,
DEC-158), and later the status changes of `status_history` (R-HIS-01) and the evidence files of `attachments`
(R-ATT-01), each written in the transaction of the change it records. The tables this area owns are listed in
`docs/ARCHITECTURE.md`, *Business areas*.

## Modules

- `AuditLogs` — the EF Core interceptor that writes the `audit_logs` rows of every `SaveChanges` (INSERT, UPDATE of
  the changed columns, DELETE) with the actor, the transaction and the correlation id of the request (R-AUD-01).
- `ActivityLog` — the activity log (STF-13): `ActivityCatalog` (each action and its area, the group of the action,
  DEC-158 (4)), recording an event in the caller's transaction, the search of one account's activity by cursor
  (DEC-134 (2)), the daily job that creates and drops the monthly partitions (DEC-134 (3)), and the check of
  `/health` that reports a missing partition.

## Public contract

- `ActivityRecordService` — `Record`: adds an event to the caller's context; the caller's `SaveChanges` writes it in
  the transaction of the operation. The caller records only an operation of a staff account or of the system
  (DEC-158 (2)).
- `ActivitySearchService` — `SearchAsync`: one page of an account's activity; the caller checks who may read it and how
  each target shows.

The interceptor is registered for every DbContext, and the API sets the actor of the request on `AuditActor`.

## Dependencies

- `Common` (clock, advisory lock keys).
- No other area: the interceptor reads the change tracker of every entity through the EF Core model only, and the
  activity log stores ids and codes only.
