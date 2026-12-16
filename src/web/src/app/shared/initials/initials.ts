const unnamedInitials = '?';
const shortNumberPattern = /^\d{1,2}$/u;

export function initialsOf(name: string | null): string {
  const words = (name ?? '').split(/\s+/u).filter((word) => word !== '');

  if (words.length === 0) {
    return unnamedInitials;
  }

  const lastWord = words[words.length - 1] ?? '';

  if (words.length > 1 && shortNumberPattern.test(lastWord)) {
    return `${firstLetterOf(words[0] ?? '')}${lastWord}`;
  }

  return words.slice(0, 2).map(firstLetterOf).join('');
}

function firstLetterOf(word: string): string {
  return (Array.from(word)[0] ?? '').toLocaleUpperCase();
}
