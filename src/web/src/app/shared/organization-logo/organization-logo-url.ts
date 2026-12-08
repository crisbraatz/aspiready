export function organizationLogoUrl(organizationId: string, version: string): string {
  return `/api/organizations/${organizationId}/logo?v=${encodeURIComponent(version)}`;
}
