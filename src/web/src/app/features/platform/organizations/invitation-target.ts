export interface InvitationTarget {
  readonly organizationId: string;
  readonly label: string;
  readonly email: string | null;
}
