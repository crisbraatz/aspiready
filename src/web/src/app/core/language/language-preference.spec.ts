import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it, vi } from 'vitest';

import { LanguageCode } from './language-code';
import { LanguagePreference } from './language-preference';

interface FakeDocument {
  cookie: string;
  location: { pathname: string; search: string; hash: string; assign: (url: string) => void };
}

describe('LanguagePreference', () => {
  function setUp(pathname: string, search = '', hash = ''): FakeDocument {
    const fakeDocument: FakeDocument = {
      cookie: '',
      location: { pathname, search, hash, assign: vi.fn<(url: string) => void>() },
    };
    TestBed.configureTestingModule({
      providers: [{ provide: DOCUMENT, useValue: fakeDocument }],
    });
    return fakeDocument;
  }

  it.each<[LanguageCode, string]>([
    ['en', '/en/invitation/name'],
    ['pt-BR', '/pt-BR/invitation/name'],
    ['es', '/es/invitation/name'],
  ])('switches /pt-BR/invitation/name to %s at %s', (code, expected) => {
    const fakeDocument = setUp('/pt-BR/invitation/name');

    TestBed.inject(LanguagePreference).switchLanguage(code);

    expect(fakeDocument.location.assign).toHaveBeenCalledWith(expected);
  });

  it('replaces every current prefix and keeps query and hash', () => {
    const fakeDocument = setUp('/es/invitation/passkey', '?a=1', '#step');

    TestBed.inject(LanguagePreference).switchLanguage('en');

    expect(fakeDocument.location.assign).toHaveBeenCalledWith('/en/invitation/passkey?a=1#step');
  });

  it('opens a URL under the language and saves the cookie', () => {
    const fakeDocument = setUp('/en/sign-in');

    TestBed.inject(LanguagePreference).openInLanguage('es', '/account/security?tab=1');

    expect(fakeDocument.cookie).toContain('aspiready-language=es');
    expect(fakeDocument.location.assign).toHaveBeenCalledWith('/es/account/security?tab=1');
  });

  it('adds the prefix when the path has none', () => {
    const fakeDocument = setUp('/');

    TestBed.inject(LanguagePreference).switchLanguage('es');

    expect(fakeDocument.location.assign).toHaveBeenCalledWith('/es');
  });

  it('stores the preference cookie for one year, Lax, Secure, on the whole site', () => {
    const fakeDocument = setUp('/en/invitation');

    TestBed.inject(LanguagePreference).switchLanguage('pt-BR');

    expect(fakeDocument.cookie).toBe(
      'aspiready-language=pt-BR; Path=/; Max-Age=31536000; SameSite=Lax; Secure',
    );
  });
});
