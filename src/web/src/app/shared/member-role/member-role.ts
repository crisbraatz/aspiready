export type MemberRole = 'administrator' | 'member';

export function isAdministrator(role: string): boolean {
  return role === 'administrator';
}

export function roleLabel(role: string): string {
  return isAdministrator(role)
    ? $localize`:@@members.role.administrator:Administrator`
    : $localize`:@@members.role.member:Member`;
}
