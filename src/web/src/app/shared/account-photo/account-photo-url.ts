export function accountPhotoUrl(
  accountId: string,
  version: string | null | undefined,
): string | null {
  return version === null || version === undefined
    ? null
    : `/api/accounts/${accountId}/photo?v=${encodeURIComponent(version)}`;
}
