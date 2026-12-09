import { MemberResponse } from '../../../api/generated/model';
import { emailParts, MemberRowData } from '../../../shared/member-row/member-row-data';

export type OrganizationMemberRow = MemberResponse & MemberRowData;

export function toMemberRow(organizationId: string, member: MemberResponse): OrganizationMemberRow {
  return {
    ...member,
    link: ['/organizations', organizationId, 'members', member.accountId],
    emailParts: emailParts(member.email),
  };
}
