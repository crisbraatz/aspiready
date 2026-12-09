export const platformPageSize = 20;

export interface PlatformPage<T> {
  readonly items: readonly T[];
  readonly page: number;
  readonly total: number;
}

export function platformPageOf<T>(response: {
  readonly items: readonly T[];
  readonly page: number | string;
  readonly total: number | string;
}): PlatformPage<T> {
  return {
    items: response.items,
    page: Number(response.page),
    total: Number(response.total),
  };
}
