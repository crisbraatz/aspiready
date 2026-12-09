import { MemberDetailResponse } from '../../../api/generated/model';

export interface MemberDialogData {
  readonly organizationId: string;
  readonly member: MemberDetailResponse;
}

export interface LostAccessResult {
  readonly kind: 'lostAccess';
}

export type MembershipDialogResult =
  | { readonly kind: 'changed'; readonly member: MemberDetailResponse }
  | { readonly kind: 'removed' | 'stale' }
  | LostAccessResult;

export type InvitationDialogResult = boolean | LostAccessResult;
