export type LanguageCode = 'en' | 'pt-BR' | 'es';

export const languageCodes: readonly LanguageCode[] = ['en', 'pt-BR', 'es'];

export function toLanguageCode(localeId: string): LanguageCode {
  if (localeId.startsWith('pt')) {
    return 'pt-BR';
  }

  if (localeId.startsWith('es')) {
    return 'es';
  }

  return 'en';
}
