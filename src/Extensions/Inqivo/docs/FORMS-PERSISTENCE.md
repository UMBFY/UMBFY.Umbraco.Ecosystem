# INQ-01D — Forms persistence (INQ-OD-02, initial slice)

**Decision record, 29 December 2026:** The owner approved the recommended Forms persistence design in the development conversation: host Umbraco NPoco tables on SQLite/SQL Server, stable GUIDs, immutable published versions, optimistic draft concurrency, no automatic permission grants, native section access plus site-root scope, and no destructive retention or stored submission data until the separate submission milestone. The original approval was limited to this initial Forms schema and migration. The subsequent owner decision for INQ-02 is recorded in [Forms domain engine](FORMS-DOMAIN.md). It is not an approval of the full permission matrix, retention/restore behavior, submission/lead/workflow schema, licence or any public API contract.

## Schema

| Table | Columns | Database constraints and indexes |
| --- | --- | --- |
| `umbfyInqivoForm` | id, siteRootKey, displayName (200), draftDefinitionJson (unbounded text), draftSchemaVersion, revision, nullable publishedVersionNumber, createdUtc/By, updatedUtc/By, nullable archivedUtc/By | Client-generated GUID PK; non-clustered index (siteRootKey, updatedUtc) |
| `umbfyInqivoFormVersion` | id, formId, versionNumber, displayName (200), schemaVersion, definitionJson (unbounded text), publishedUtc/By | Client-generated GUID PK; FK to form with no cascade; unique (formId, versionNumber) |

Both tables live in the site's existing Umbraco database. A form is identified by its stable GUID; display names need not be unique. Version numbers start at one per form. A draft can exist without a published version. The nullable publication pointer deliberately avoids a circular foreign key; the application must enforce that the selected version belongs to the same form inside the publication transaction. UTC timestamps and user GUIDs are set by the server-side application. The schema permits opaque definition text only; the typed field model and versioned JSON contract belong to INQ-02. No submission/response data or secrets are stored here.

## Lifecycle and scope invariants for the next application slice

- Every form must belong to one existing, authorized site root. No Guid.Empty/global scope and no implicit permission grants. Resolve trusted root identity server-side using the authenticated user's allowed content scope and native section access; a missing/deleted root fails closed. Every query, count, version lookup and mutation must include scope, even when a caller knows a GUID. Versions inherit scope via their parent.
- Draft updates use a compare-and-set condition on id, siteRootKey and expected revision. Validate the draft on the server, write revision + 1 and actor/time together, and report an explicit conflict on a zero-row update. Never allow the browser to assign the actor, site identity or revision.
- Publish only from the expected draft revision in one transaction: append a new version, move the publication pointer and advance the form revision. Published versions are application-immutable; the unique key prevents duplicate numbers. This migration does **not** create database triggers enforcing immutability, a write service or a version allocator.
- Archive records and preserves historical versions. No hard delete, automatic cleanup, restore workflow, schedule or archive endpoint is introduced here. The separately approved policy will define those actions and existing-version behavior. No destructive operation is implemented.

## Migration and validation

Umbraco discovers the package-scoped migration for `UMBFY.Umbraco.Inqivo`; state `inqivo-forms-v1`. Create the parent first, then child, using the existing NPoco annotation/Umbraco migration convention. The existence guards allow replay of the same completed step without dropping/replacing records; arbitrary manual schema corruption is not repaired. Future changes must append new states instead of editing deployed migrations.

The new Inqivo migrations workflow uses a four-job U17/U18 × SQLite/SQL Server matrix. It boots a fresh disposable real Umbraco host with Inqivo and standard transitive dependencies, checks table presence and selected provider, replays the plan from the empty state against sample rows, verifies round-trips and real uniqueness/FK constraints, and tests the draft compare-and-set statement shape. The latter is a database capability check, not proof of runtime authorization. SQL Server uses a temporary local test container; missing required connection fails, never silently falls back to SQLite. The browser and foundation workflows still check the unchanged preview UI and section restrictions.

Local tests (SDK and npm required):

```sh
npm ci
dotnet test src/Extensions/Inqivo/tests/UMBFY.Umbraco.Inqivo.HostTests -c Release -p:UmbracoChannel=17
dotnet test src/Extensions/Inqivo/tests/UMBFY.Umbraco.Inqivo.HostTests -c Release -p:UmbracoChannel=18
```

For the SQL Server variant, set `INQIVO_MIGRATION_PROVIDER=sqlserver` and `INQIVO_SQLSERVER_CONNECTION` to the connection string of a disposable test server with create/drop database rights. Never target production. Commit only NuGet-generated lock files after a successful restore. Review the four test jobs and the existing foundation/browser CI before merge. The schema adds no new UI; [the preceding browser evidence](evidence/inq-01c/README.md) remains the UI reference.
