import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonToggleGroupHarness } from '@angular/material/button-toggle/testing';
import { By } from '@angular/platform-browser';
import { beforeEach, describe, expect, it, type Mock, vi } from 'vitest';

import { Appearance, AppearanceChoice } from '../../../../core/appearance/appearance';
import { LanguageCode } from '../../../../core/language/language-code';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { PreferenceOutcome, Preferences } from '../preferences';
import { PreferencesPage } from './preferences-page';

describe('PreferencesPage', () => {
  let changeLanguage: Mock<(language: LanguageCode) => Promise<PreferenceOutcome>>;
  let changeAppearance: Mock<(appearance: AppearanceChoice) => Promise<PreferenceOutcome>>;
  let switchLanguage: Mock<(code: LanguageCode) => void>;
  let select: Mock<(choice: AppearanceChoice) => void>;
  const choice = signal<AppearanceChoice>('System');

  beforeEach(() => {
    changeLanguage = vi.fn(() => Promise.resolve({ kind: 'saved' }));
    changeAppearance = vi.fn(() => Promise.resolve({ kind: 'saved' }));
    switchLanguage = vi.fn();
    select = vi.fn((next: AppearanceChoice) => {
      choice.set(next);
    });
    choice.set('System');
  });

  async function render(mode: 'single' | 'multi' = 'multi'): Promise<{
    element: HTMLElement;
    loader: HarnessLoader;
    selectLanguage: (code: LanguageCode) => Promise<void>;
  }> {
    TestBed.configureTestingModule({
      providers: [
        { provide: Preferences, useValue: { changeLanguage, changeAppearance } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
        { provide: LocalizationSettings, useValue: { mode: signal(mode) } },
        { provide: Appearance, useValue: { choice, select } },
      ],
    });
    const fixture = TestBed.createComponent(PreferencesPage);
    await fixture.whenStable();

    return {
      element: fixture.nativeElement as HTMLElement,
      loader: TestbedHarnessEnvironment.loader(fixture),
      selectLanguage: async (code) => {
        fixture.debugElement
          .query(By.directive(LanguageSelector))
          .injector.get(LanguageSelector)
          .languageChange.emit(code);
        await fixture.whenStable();
      },
    };
  }

  it('shows the language and appearance cards', async () => {
    const { element } = await render();

    const titles = Array.from(element.querySelectorAll('h3')).map((title) =>
      title.textContent.trim(),
    );

    expect(titles).toEqual(['Language', 'Appearance']);
    expect(element.querySelector('app-language-selector')).not.toBeNull();
  });

  it('hides the language card in a single-language installation', async () => {
    const { element } = await render('single');

    const titles = Array.from(element.querySelectorAll('h3')).map((title) =>
      title.textContent.trim(),
    );

    expect(titles).toEqual(['Appearance']);
    expect(element.querySelector('app-language-selector')).toBeNull();
  });

  it('saves the language and then reloads into it', async () => {
    const { selectLanguage } = await render();

    await selectLanguage('pt-BR');

    expect(changeLanguage).toHaveBeenCalledExactlyOnceWith('pt-BR');
    expect(switchLanguage).toHaveBeenCalledExactlyOnceWith('pt-BR');
  });

  it('keeps the current language and shows the error when the save fails', async () => {
    changeLanguage.mockResolvedValue({ kind: 'failed', problemCode: 'problem.generic' });
    const { element, selectLanguage } = await render();

    await selectLanguage('es');

    expect(switchLanguage).not.toHaveBeenCalled();
    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Something went wrong. Try again.',
    );
  });

  it('shows the wait when the language save is rate limited', async () => {
    changeLanguage.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 30 });
    const { element, selectLanguage } = await render();

    await selectLanguage('es');

    expect(switchLanguage).not.toHaveBeenCalled();
    expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
  });

  it('shows the current appearance as pressed', async () => {
    choice.set('Dark');
    const { loader } = await render();

    const group = await loader.getHarness(MatButtonToggleGroupHarness);
    const toggles = await group.getToggles();

    expect(await Promise.all(toggles.map((toggle) => toggle.getText()))).toEqual([
      'System',
      'Light',
      'Dark',
    ]);
    expect(await Promise.all(toggles.map((toggle) => toggle.isChecked()))).toEqual([
      false,
      false,
      true,
    ]);
  });

  it('applies the appearance at once and saves it', async () => {
    const { loader } = await render();
    const group = await loader.getHarness(MatButtonToggleGroupHarness);

    await (await group.getToggles({ text: 'Dark' }))[0].check();

    expect(select).toHaveBeenCalledExactlyOnceWith('Dark');
    expect(changeAppearance).toHaveBeenCalledExactlyOnceWith('Dark');
  });

  it('reflects an appearance change made from the top bar toggle', async () => {
    const { loader } = await render();
    const group = await loader.getHarness(MatButtonToggleGroupHarness);

    choice.set('Dark');

    const toggles = await group.getToggles();

    expect(await Promise.all(toggles.map((toggle) => toggle.isChecked()))).toEqual([
      false,
      false,
      true,
    ]);
  });

  it('exposes the toggles as native buttons so the keyboard works', async () => {
    const { element } = await render();

    const buttons = element.querySelectorAll('mat-button-toggle button');

    expect(buttons).toHaveLength(3);
    expect(element.querySelector('mat-button-toggle-group')?.getAttribute('aria-labelledby')).toBe(
      'preferences-appearance-title',
    );
  });

  it('keeps the local appearance and shows the error when the save fails', async () => {
    changeAppearance.mockResolvedValue({ kind: 'failed', problemCode: 'problem.generic' });
    const { element, loader } = await render();
    const group = await loader.getHarness(MatButtonToggleGroupHarness);

    await (await group.getToggles({ text: 'Light' }))[0].check();

    expect(choice()).toBe('Light');
    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Something went wrong. Try again.',
    );
  });
});
