import { ESCAPE } from '@angular/cdk/keycodes';
import { ApplicationRef, Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatBottomSheet } from '@angular/material/bottom-sheet';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { AccountAppearance } from '../../../core/account-preferences/account-appearance';
import { LanguagePreference } from '../../../core/language/language-preference';
import { LocalizationSettings } from '../../../core/language/localization-settings';
import { LandingMenuSheet } from './landing-menu-sheet';

function fail(message: string): never {
  throw new Error(message);
}

@Component({ template: '' })
class SignInStub {}

function escapePressed(): KeyboardEvent {
  const event = new KeyboardEvent('keydown', { key: 'Escape', code: 'Escape', bubbles: true });
  Object.defineProperty(event, 'keyCode', { value: ESCAPE });

  return event;
}

describe('LandingMenuSheet', () => {
  const switchLanguage = vi.fn<(code: string) => void>();

  afterEach(() => {
    TestBed.inject(MatBottomSheet).dismiss();
    document.body.querySelectorAll(':scope > button').forEach((button) => {
      button.remove();
    });
  });

  beforeEach(() => {
    switchLanguage.mockReset();
    localStorage.clear();
  });

  async function open(mode = 'multi'): Promise<{ opener: HTMLButtonElement; sheet: HTMLElement }> {
    TestBed.configureTestingModule({
      providers: [
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
        provideRouter([{ path: 'sign-in', component: SignInStub }]),
        { provide: LocalizationSettings, useValue: { mode: signal(mode) } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
        { provide: AccountAppearance, useValue: { save: vi.fn() } },
      ],
    });
    const opener = document.createElement('button');
    document.body.append(opener);
    opener.focus();
    TestBed.inject(MatBottomSheet).open(LandingMenuSheet);
    await TestBed.inject(ApplicationRef).whenStable();

    return {
      opener,
      sheet:
        document.querySelector<HTMLElement>('app-landing-menu-sheet') ??
        fail('The menu sheet did not open.'),
    };
  }

  function sheetContainer(): HTMLElement | null {
    return document.querySelector<HTMLElement>('.mat-bottom-sheet-container');
  }

  it('offers Sign in, language, appearance and Close', async () => {
    const { sheet } = await open();

    expect(sheet.querySelector('a[href="/sign-in"]')?.textContent).toContain('Sign in');
    expect(sheet.querySelector('mat-select')).not.toBeNull();
    expect(sheet.querySelector('app-appearance-toggle button')).not.toBeNull();
    expect(sheet.querySelector('button[aria-label="Close menu"]')).not.toBeNull();
  });

  it('leaves out the language selector in single mode', async () => {
    const { sheet } = await open('single');

    expect(sheet.querySelector('mat-select')).toBeNull();
  });

  it('moves focus into the sheet', async () => {
    await open();

    await vi.waitFor(() => {
      expect(sheetContainer()?.contains(document.activeElement)).toBe(true);
    });
  });

  it('closes with the Close button and gives focus back to the opener', async () => {
    const { opener, sheet } = await open();

    sheet.querySelector<HTMLButtonElement>('button[aria-label="Close menu"]')?.click();

    await vi.waitFor(() => {
      expect(document.querySelector('app-landing-menu-sheet')).toBeNull();
    });
    expect(document.activeElement).toBe(opener);
  });

  it('closes with Escape', async () => {
    const { sheet } = await open();

    sheet.dispatchEvent(escapePressed());

    await vi.waitFor(() => {
      expect(document.querySelector('app-landing-menu-sheet')).toBeNull();
    });
  });

  it('closes when Sign in is chosen', async () => {
    const { sheet } = await open();

    sheet.querySelector<HTMLAnchorElement>('a[href="/sign-in"]')?.click();

    await vi.waitFor(() => {
      expect(document.querySelector('app-landing-menu-sheet')).toBeNull();
    });
  });
});
