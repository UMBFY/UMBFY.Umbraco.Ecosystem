# INQ-07B — scoped contact and lead management

Owner approval: INQ-07B (issue #309), extending INQ-OD-02 and INQ-07A. No new database tables or columns, licensing changes, provider execution, automatic matching or merging, scheduling, retries, retention, public read API or changes to the existing submission erasure permission.

## Authorization

Every operation requires an authenticated approved, unlocked Umbraco backoffice user, the native Inqivo section, whole-root start-node scope and native Browse access, plus the appropriate operation grants. Native Administrators inherit all existing grants without configuration per the [1 January 2027 owner decision](V1-ARCHITECTURE.md); other groups follow the existing deny-by-default host allowlist convention (no implicit Forms or submission access). Management and deletion each require lead view plus their respective independent grant; neither implies the other.

| Host configuration path | Purpose |
| --- | --- |
| `UMBFY:Inqivo:Leads:ViewGroupKeys` | Browse contacts, leads and activity |
| `UMBFY:Inqivo:Leads:ManageGroupKeys` | Create/update contacts/leads, explicitly change status, associate/detach submissions (also requires submission read) |
| `UMBFY:Inqivo:Leads:DeleteGroupKeys` | Confirmed manual deletion of a contact or lead |

Each is an array of actual user-group GUID strings, as in the existing workflow and submission grants. Empty/malformed arrays deny access for non-administrators. No new settings UI changes the allowlists. Associated submission metadata and link/unlink require the **independent existing submission read grant**; a lead view/manage/delete grant never exposes response values or consent data, or authorizes submission deletion or export. Site lists are filtered by server-resolved scope and view grant.

## Management contract

Authenticated, no-store versioned backoffice routes under `/umbraco/management/api/v1/umbfy/inqivo/leads` provide scoped site and grant discovery, paginated search, detail, creation, update, lead activity, association history, link/unlink and confirmed individual erase. Names are searched in bounded POST bodies rather than URLs. List results are minimal; email and phone appear only on authorized contact detail. No visitor values or raw persistence definitions are exposed. Requests are size-bounded and reject unknown/duplicate properties. Site/actor are always resolved rather than accepted from payload.

Contact editing/deletion compares the exact persisted UTC update timestamp; lead editing/deletion requires the expected revision. Status transitions append metadata-only activity atomically. Leads start as New, may have no contact, and a contact can be chosen from the scoped contact list. No implicit state transition, copying of submission values, automatic contact matching or merge.

Lead link/unlink takes the form fence then the lead fence. Link selection uses the existing authorized submission metadata list; the exact form/root/version/submission relationship is verified server-side. The existing individual submission-erasure transaction is unchanged and still removes the association. The lead row fence serializes lead deletion, management writes and association writes; a contact fence serializes contact creation/attachment and contact deletion.

## Manual privacy actions

The independent deletion grant and explicit user confirmation are required. Deleting a lead removes its associations and operational activity transactionally, leaving independently entered contacts, original submissions, consent evidence and workflow records untouched. Deleting a contact is rejected while any lead links to it; detach or delete those leads explicitly, then retry with a current timestamp. No bulk erase, retention, restore, or cascading submission erasure. Lead/contact deletion does not create a new durable privacy audit table in this milestone; the existing submission metadata-only audit history remains unchanged. Separate durable contact/lead erasure audit or contact/lead export requires a separately approved contract. Previously downloaded/external records and backups are not retracted.

## Backoffice

Native Leads navigation under Inqivo with Leads/Contacts views, site selector, name/status filters and pagination. Native sidebar for detail/create/edit, scoped contact selector, status history and authorized associated submission metadata with a paginated record selector. Native confirmation popups for status change, association removal/addition, unsaved-change discard and permanent deletion. On root change or disconnect, abort work and clear private state. Unauthorized actions are not displayed and are also rejected server-side.

Assignment, follow-up, notes, reviewed merge, lead analytics and automatic workflow actions remain gated.

## INQ-07C

See [Lead ownership, follow-up and notes](LEAD-FOLLOW-UP.md) for the additive migration, native picker, independent grants and deletion-audit contract.


INQ-08E preserves manual grants and adds source-owned CRM records. Their contact and source links cannot be reassigned or removed; deleting the original submission erases the generated pair and dependent CRM work. See the [approved automation and erasure contract](WORKFLOW-LEADS.md).
