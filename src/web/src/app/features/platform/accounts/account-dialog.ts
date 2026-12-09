import { PlatformAccountDetailResponse } from '../../../api/generated/model';

export interface AccountDialogData {
  readonly account: PlatformAccountDetailResponse;
}

export type AccountDialogResult =
  | { readonly kind: 'changed'; readonly account: PlatformAccountDetailResponse }
  | { readonly kind: 'stale' | 'forbidden' | 'notFound' };
