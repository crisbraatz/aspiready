import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';

import { LanguageCode, languageCodes } from './language-code';

const cookieName = 'aspiready-language';
const oneYearInSeconds = String(60 * 60 * 24 * 365);

@Injectable({ providedIn: 'root' })
export class LanguagePreference {
  private readonly document = inject(DOCUMENT);

  save(code: LanguageCode): void {
    this.document.cookie = `${cookieName}=${code}; Path=/; Max-Age=${oneYearInSeconds}; SameSite=Lax; Secure`;
  }

  switchLanguage(code: LanguageCode): void {
    this.save(code);

    const { pathname, search, hash } = this.document.location;
    this.document.location.assign(`${withLanguagePrefix(pathname, code)}${search}${hash}`);
  }

  openInLanguage(code: LanguageCode, url: string): void {
    this.save(code);
    this.document.location.assign(`/${code}${url}`);
  }
}

function withLanguagePrefix(pathname: string, code: LanguageCode): string {
  const segments = pathname.split('/').filter((segment) => segment !== '');
  const [first] = segments;
  const rest = languageCodes.some((languageCode) => languageCode === first)
    ? segments.slice(1)
    : segments;

  return `/${[code, ...rest].join('/')}`;
}
