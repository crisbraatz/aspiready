const unnamedInitials = '?';

export function organizationInitials(name: string | null): string {
  const words = (name ?? '').split(/\s+/u).filter((word) => word !== '');

  if (words.length === 0) {
    return unnamedInitials;
  }

  return words
    .slice(0, 2)
    .map((word) => (Array.from(word)[0] ?? '').toLocaleUpperCase())
    .join('');
}
