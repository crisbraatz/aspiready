import type { OrganizationPersonResponse } from './organizationPersonResponse';

/**
 * One change in the history of a note.
 */
export interface NoteHistoryEntryResponse {
  /** What happened, either `created` or `edited`. */
  action: string;
  /** Who made the change. */
  actor: OrganizationPersonResponse;
  /** When the change happened. */
  occurredAt: string;
}
