# Organization notes (example business feature)

Delivered 2026-12-16 · `tailor-add-feature`

## Problem

Every organization had its own database since the scaffold, but nothing ever wrote to it: `OrganizationDbContext`
had no tables, no handler had committed through Wolverine's `InvokeForTenantAsync`, and the per-organization
outbox was never used. Adopters had no worked example of a feature that lives inside an organization, from screen
to database.

## Solution

Notes are a deliberately simple example business feature. Members of an organization write short notes, and the
feature exercises the whole organization data path: a membership gate before the organization database is opened,
EF Core writes in that database, a business activity table (ids only) in the same transaction, a cascaded message
through the organization's outbox, the Worker sending an e-mail, and one migration lineage applied to every
organization database. The empty state and the README say it is an example to remove before building the real
product, and the README lists the removal steps. Every organization has the same schema and features; there are no
per-organization features.

## Flow

1. "Notes" sits in the app sidebar between Members and Settings. The list shows the newest edit first, 20 per page,
   with title, excerpt, author and date, and a title search kept in the address.
2. Any active member creates a note: title 1 to 120 characters, plain text body up to 4,000.
3. The detail shows the note and a History card (who created and edited it, and when).
4. Only the active author edits, with `If-Match`. On a conflict the form loads the latest version with a notice
   and keeps the typed text in a "Your unsaved text" disclosure with Copy.
5. The author or an organization Administrator deletes after a confirmation. The note is removed for good; only the
   activity row (ids) remains. When an Administrator deletes someone else's note, the author gets an e-mail without
   the note's content.
6. Author labels follow the current membership: active → name and photo; removed or blocked → "Former member";
   deleted account → "Deleted account". Nobody edits such a note; Administrators can still delete it.

## Acceptance criteria

| # | Criterion | Tests |
|---|---|---|
| AC1 | A member of A only sees and changes notes in A's database; a note id from B answers `404` like an unknown id. | `NoteIsolationTests.cs`; e2e `notes/notes-isolation.spec.ts` |
| AC2 | Outsiders, removed or blocked members and suspended organizations get the organization refusal; a platform administrator alone gets no access. | `NoteAccessTests.cs`; `OrganizationWorkspaceTests.cs` |
| AC3 | Create validates title and body, stores the note with author and dates, and writes the "created" activity in the same transaction; a failure rolls everything back. | `CreateNoteTests.cs`; `NoteTextTests.cs`; `note-editor-page.spec.ts`; e2e `notes/notes.spec.ts` |
| AC4 | The list is ordered by last edit, 20 per page, with excerpt, author and date, and a title search. | `ListNotesTests.cs`; `notes-page.spec.ts`; e2e `notes/notes.spec.ts` |
| AC5 | Only the active author edits; a stale or missing version answers `412` and the page reloads with a notice keeping the draft; "edited" activity in the same transaction. | `EditNoteTests.cs`; `NoteConcurrencyTests.cs`; `note-editor-page.spec.ts`; e2e `notes/notes.spec.ts` |
| AC6 | The author or an Administrator deletes after confirmation; members cannot delete others' notes; only the activity row remains. | `DeleteNoteTests.cs`; `delete-note-dialog.spec.ts`; e2e `notes/notes.spec.ts` |
| AC7 | An Administrator deleting someone else's note queues the e-mail in the organization outbox in the same transaction; the Worker sends it in the account language without content; a failed transaction sends nothing. | `NoteOutboxTests.cs`; `SendNoteDeletedEmailHandlerTests.cs`; `NoteDeletedEmailComposerTests.cs`; e2e `notes/note-deleted-email.spec.ts` |
| AC8 | The detail shows who created and edited the note and when. | `GetNoteTests.cs`; `note-detail-page.spec.ts` |
| AC9 | Removed or blocked authors show "Former member", deleted accounts "Deleted account"; nobody edits; Administrators delete. | `OrganizationPeopleTests.cs`; `GetNoteTests.cs`; e2e `notes/note-author-left.spec.ts` |
| AC10 | The Worker applies the notes migration to every organization database, new and existing; a failed or stale organization answers `503 organization.unavailable` alone. | `OrganizationNotesMigrationTests.cs`; `BootstrapRunnerTests.ExistingOrganizationDatabasesReceiveTheNotesMigration`; `OrganizationWorkspaceTests.cs` |
| AC11 | Writes are limited per account (`429` with `Retry-After`, `503` with Valkey down); no title, body, names or e-mails in logs, traces, activities, audit or messages. | `NoteRateLimitTests.cs`; `RateLimitingOptionsTests.cs`; `NotesPrivacyTests.cs` |
| AC12 | "Notes" comes from the navigation registry between Members and Settings; the empty state and README call it an example and the README lists the removal steps. | `notes.navigation.spec.ts`; `notes-page.spec.ts`; README |
| AC13 | Every screen and the e-mail exist in en, pt-BR and es and pass axe WCAG 2.2 AA in light and dark at 390, 768, 1024 and 1440 px. | e2e `notes/notes-language.spec.ts`; `visual/notes-screens.spec.ts`; `ng build --localize` |

## Threats and mitigations

| Threat | Mitigation | Tests |
|---|---|---|
| Cross-organization access by changing ids | `OrganizationWorkspace` checks the active membership in the platform database first; the tenant id comes only from the authorized route; unknown and foreign notes answer the same `404` | `NoteIsolationTests.cs`; `NoteAccessTests.cs` |
| Editing or deleting someone else's note through the API | Row lock (`FOR UPDATE`), then author or Administrator check on the server | `EditNoteTests.cs`; `DeleteNoteTests.cs`; `NoteConcurrencyTests.cs` |
| Lost updates | `If-Match` on the row version, `412` | `EditNoteTests.cs` |
| Repudiation | Activity row in the same transaction | `CreateNoteTests.cs`; `DeleteNoteTests.cs` |
| Disclosure of note content or people | Ids only in logs, traces, activities and messages; e-mail without content; people labels only for active members | `NotesPrivacyTests.cs`; `OrganizationPeopleTests.cs` |
| Flooding | `NoteChanges` per-account limit and server-side size limits | `NoteRateLimitTests.cs` |
| Script injection | Plain text bound with `textContent`; control and bidirectional characters rejected | `NoteTextTests.cs`; `note-detail-page.spec.ts` |
| E-mail sent for a failed delete | Message cascaded into the organization outbox of the same transaction | `NoteOutboxTests.cs` |

Residual: a removed or blocked author still receives the notice e-mail but has no access to notes.

## Modules

- **Core**: `Features/Notes/{Reading, Writing/{CreateNote, EditNote, DeleteNote}, Notifications}`,
  `Features/Organizations/{Workspace, People}` (`OrganizationWorkspace`, `OrganizationPeople`), the
  `[OrganizationDatabase]` marker, `OrganizationActivity`, `OrganizationSchema.CurrentVersion`.
- **Api**: `Features/Notes/...` endpoints (OpenAPI tag `Notes`), `Features/Organizations/{People, Workspace}`
  shared mappings, `NoteChanges` rate-limit policy, `note.*` and `organization.unavailable` problems, `412` mapping.
- **Worker**: `SendNoteDeletedEmailHandler` (`[NonTransactional]`) on the `note-notification-email` queue.
- **Web**: `features/notes/` (list, detail, editor, delete dialog, `notes.navigation.ts`),
  `shared/organization-person/`.

## Data changes

Organization databases, additive. Migration `20261216150902_OrganizationNotes` creates `Notes` and
`OrganizationActivities`. The platform model excludes organization-database configurations, so the platform
database gets nothing. Nothing is backfilled.

## Decisions during execution and review

- ADR 0027 records the membership gate, the model split, the `503 organization.unavailable` schema check, the
  `InvokeForTenantAsync` commit path, cascaded outbox messages, `[NonTransactional]` Worker handlers that only read
  the platform database (otherwise the tenant inbox row stays `Incoming`), and the business activity table.
- Test PostgreSQL runs with `max_connections=1000`, because each organization database has its own pool.
- On a `412` the editor keeps the person's draft visible (security review recommendation).
- The shared Api people and workspace mappings live under `Organizations`, so removing notes keeps them.
