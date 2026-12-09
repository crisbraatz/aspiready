import { PlatformOrganizationDetailResponse } from '../../../api/generated/model';

export interface OrganizationSuspensionDialogData {
  readonly organization: PlatformOrganizationDetailResponse;
}

export type OrganizationSuspensionDialogResult =
  | { readonly kind: 'changed'; readonly organization: PlatformOrganizationDetailResponse }
  | { readonly kind: 'stale' | 'forbidden' | 'notFound' };
