import type { NoteSummaryResponse } from './noteSummaryResponse';

/**
 * One page of notes, the most recently edited first.
 */
export interface NotesResponse {
  /** The notes of the page. */
  items: NoteSummaryResponse[];
  /**
   * The page number, starting at 1.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  page: number | string;
  /**
   * The number of notes per page.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  pageSize: number | string;
  /**
   * The number of notes that match.
   * @pattern ^-?(?:0|[1-9]\d*)$
   */
  total: number | string;
}
