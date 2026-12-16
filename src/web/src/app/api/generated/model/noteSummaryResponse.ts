import type { OrganizationPersonResponse } from './organizationPersonResponse';

/**
 * A note as the list shows it.
 */
export interface NoteSummaryResponse {
  /** The identifier of the note. */
  noteId: string;
  /** The title. */
  title: string;
  /** The first 160 characters of the text with whitespace collapsed, ending with an ellipsis when it was cut. */
  excerpt: string;
  /** The member who wrote the note. */
  author: OrganizationPersonResponse;
  /** When the note was last edited. */
  editedAt: string;
}
