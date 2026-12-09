export interface MemberRowData {
  readonly accountId: string;
  readonly name: string;
  readonly email: string;
  readonly emailParts: readonly string[];
  readonly link: readonly string[];
}

export function emailParts(email: string): readonly string[] {
  return email.split(/(?<=[.@])/u);
}
