/**
 * The content of a new note.
 */
export interface CreateNoteRequest {
  /**
   * The title; whitespace around it is trimmed, 1 to 120 characters, without control characters.
   * @nullable
   */
  title: string | null;
  /**
   * The plain text, up to 4000 characters; line breaks and tabs are allowed. May be empty.
   * @nullable
   */
  body: string | null;
}
