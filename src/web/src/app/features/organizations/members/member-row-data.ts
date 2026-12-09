import { MemberResponse } from '../../../api/generated/model';

export interface MemberRowData extends MemberResponse {
  readonly link: readonly string[];
  readonly emailParts: readonly string[];
}

export function emailParts(email: string): readonly string[] {
  return email.split(/(?<=[.@])/u);
}

export function toMemberRow(organizationId: string, member: MemberResponse): MemberRowData {
  return {
    ...member,
    link: ['/organizations', organizationId, 'members', member.accountId],
    emailParts: emailParts(member.email),
  };
}
