export const defaultReturnUrl = '/account/security';

export function toReturnUrl(value: unknown): string | null {
  if (typeof value !== 'string' || !value.startsWith('/')) {
    return null;
  }

  if (value.startsWith('//') || value.includes('\\') || hasControlCharacter(value)) {
    return null;
  }

  return value;
}

export function resolveReturnUrl(value: unknown): string {
  return toReturnUrl(value) ?? defaultReturnUrl;
}

function hasControlCharacter(value: string): boolean {
  return Array.from(value).some((character) => {
    const code = character.codePointAt(0) ?? 0;

    return code <= 0x1f || code === 0x7f;
  });
}
