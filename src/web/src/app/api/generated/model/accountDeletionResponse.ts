import type { DeletionBlockerResponse } from './deletionBlockerResponse';

/**
 * What currently stops the signed-in account from being deleted.
 */
export interface AccountDeletionResponse {
  /** The blockers. Empty when the account can be deleted. */
  blockers: DeletionBlockerResponse[];
}
