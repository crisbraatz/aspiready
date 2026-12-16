import type { NoteHistoryEntryResponse } from './noteHistoryEntryResponse';
import type { OrganizationPersonResponse } from './organizationPersonResponse';

/**
 * A note with its history.
 */
export interface NoteResponse {
  /** The identifier of the note. */
  noteId: string;
  /** The title, 1 to 120 characters. */
  title: string;
  /** The plain text, up to 4000 characters. Line breaks are kept; it is never interpreted as markup. */
  body: string;
  /** The member who wrote the note. */
  author: OrganizationPersonResponse;
  /** When the note was created. */
  createdAt: string;
  /** When the note was last edited; equal to `createdAt` until the first edit. */
  editedAt: string;
  /**
   * The row version of the note; send it in the `If-Match` header when editing.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  version: number | string;
  /** Whether the signed-in account can edit the note (only its author). */
  canEdit: boolean;
  /** Whether the signed-in account can delete the note (its author or an administrator). */
  canDelete: boolean;
  /** The 20 most recent changes, newest first. */
  history: NoteHistoryEntryResponse[];
  /**
   * How many changes the note has in total.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  historyTotal: number | string;
}
