import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { beforeEach, describe, expect, it, type MockInstance, vi } from 'vitest';

import { Appearance } from '../appearance/appearance';
import { LanguageCode } from '../language/language-code';
import { LanguagePreference } from '../language/language-preference';
import { SignedInPreferences } from './signed-in-preferences';

describe('SignedInPreferences', () => {
  const save = vi.fn<(code: LanguageCode) => void>();
  const openInLanguage = vi.fn<(code: LanguageCode, url: string) => void>();
  let navigateByUrl: MockInstance<Router['navigateByUrl']>;

  beforeEach(() => {
    save.mockReset();
    openInLanguage.mockReset();
  });

  function setUp(localeId: string): SignedInPreferences {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: LOCALE_ID, useValue: localeId },
        { provide: LanguagePreference, useValue: { save, openInLanguage } },
      ],
    });
    navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    return TestBed.inject(SignedInPreferences);
  }

  it('stores and applies the appearance of the account', () => {
    const preferences = setUp('en');

    preferences.remember({ language: 'en', appearance: 'Dark' });

    expect(TestBed.inject(Appearance).choice()).toBe('Dark');
    expect(localStorage.getItem('aspiready-appearance')).toBe('Dark');
    expect(document.documentElement.style.colorScheme).toBe('dark');
  });

  it('ignores an appearance it does not know', () => {
    const preferences = setUp('en');

    preferences.remember({ language: 'en', appearance: 'Sepia' });

    expect(TestBed.inject(Appearance).choice()).toBe('System');
  });

  it('saves the language of the account', () => {
    const preferences = setUp('en');

    preferences.remember({ language: 'pt-BR', appearance: 'System' });

    expect(save).toHaveBeenCalledExactlyOnceWith('pt-BR');
  });

  it('navigates in the app when the account language is the running locale', async () => {
    const preferences = setUp('es');
    preferences.remember({ language: 'es', appearance: 'System' });

    await preferences.land('/account/security?tab=1');

    expect(navigateByUrl).toHaveBeenCalledExactlyOnceWith('/account/security?tab=1');
    expect(openInLanguage).not.toHaveBeenCalled();
  });

  it('navigates in the app for a regional variant of the running locale', async () => {
    const preferences = setUp('pt');
    preferences.remember({ language: 'pt-BR', appearance: 'System' });

    await preferences.land('/account/security');

    expect(navigateByUrl).toHaveBeenCalledExactlyOnceWith('/account/security');
  });

  it('loads the return URL in the account language when it differs', async () => {
    const preferences = setUp('en');
    preferences.remember({ language: 'es', appearance: 'Dark' });

    await preferences.land('/account/security?tab=1');

    expect(openInLanguage).toHaveBeenCalledExactlyOnceWith('es', '/account/security?tab=1');
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  it('navigates in the app when the account language is empty or unknown', async () => {
    const preferences = setUp('en');
    preferences.remember({ language: '', appearance: 'System' });

    await preferences.land('/account/security');

    expect(navigateByUrl).toHaveBeenCalledExactlyOnceWith('/account/security');
    expect(save).not.toHaveBeenCalled();
  });

  it('uses each remembered language once', async () => {
    const preferences = setUp('en');
    preferences.remember({ language: 'es', appearance: 'System' });
    await preferences.land('/account/security');

    await preferences.land('/account/profile');

    expect(openInLanguage).toHaveBeenCalledTimes(1);
    expect(navigateByUrl).toHaveBeenCalledExactlyOnceWith('/account/profile');
  });
});
