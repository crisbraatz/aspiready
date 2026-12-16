import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatBottomSheet } from '@angular/material/bottom-sheet';
import { MatMenuHarness } from '@angular/material/menu/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { AccountAppearance } from '../../../core/account-preferences/account-appearance';
import { LanguagePreference } from '../../../core/language/language-preference';
import { LocalizationSettings } from '../../../core/language/localization-settings';
import { LandingPage } from './landing-page';

describe('LandingPage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();

  afterEach(() => {
    TestBed.inject(MatBottomSheet).dismiss();
  });

  beforeEach(() => {
    switchLanguage.mockReset();
    localStorage.clear();
  });

  async function render(mode = 'multi'): Promise<{
    element: HTMLElement;
    fixture: ComponentFixture<LandingPage>;
    loader: HarnessLoader;
  }> {
    TestBed.configureTestingModule({
      providers: [
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
        provideRouter([]),
        { provide: LocalizationSettings, useValue: { mode: signal(mode) } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
        { provide: AccountAppearance, useValue: { save: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(LandingPage);
    await fixture.whenStable();

    return {
      element: fixture.nativeElement as HTMLElement,
      fixture,
      loader: TestbedHarnessEnvironment.loader(fixture),
    };
  }

  function overlayText(): string {
    return document.querySelector('.cdk-overlay-container')?.textContent ?? '';
  }

  it('fills exactly one viewport and never scrolls', async () => {
    const { element } = await render();
    const page = element.querySelector('div');

    expect(page?.classList.contains('h-dvh')).toBe(true);
    expect(page?.classList.contains('overflow-y-auto')).toBe(true);
    expect(page?.classList.contains('overflow-x-clip')).toBe(true);
    expect(element.querySelector('footer')).toBeNull();
  });

  it('states the headline and the invitation note', async () => {
    const { element } = await render();

    expect(element.querySelector('h1')?.textContent).toContain('Start your SaaS');
    expect(element.textContent).toContain('Accounts are created by invitation.');
  });

  it('offers Sign in as the only primary action and no Create account', async () => {
    const { element } = await render();
    const primary = element.querySelectorAll('a.mat-mdc-unelevated-button');

    expect(primary).toHaveLength(1);
    expect(primary[0].getAttribute('href')).toBe('/sign-in');
    expect(primary[0].textContent).toContain('Sign in');
    expect(element.textContent).not.toMatch(/create account/iu);
  });

  it('puts the skip link first and sends it to the main region', async () => {
    const { element } = await render();
    const link = element.querySelector<HTMLAnchorElement>('app-skip-link a');
    const main = element.querySelector<HTMLElement>('main#main-content');

    link?.click();

    expect(link?.getAttribute('href')).toBe('#main-content');
    expect(document.activeElement).toBe(main);
  });

  it('shows the decorative peak next to the content', async () => {
    const { element } = await render();

    expect(element.querySelector('app-ready-peak[aria-hidden="true"] svg')).not.toBeNull();
  });

  it('offers the language menu and the appearance toggle in the top bar', async () => {
    const { element, loader } = await render();

    const menu = await loader.getHarness(MatMenuHarness);
    await menu.clickItem({ text: /Español/u });

    expect(element.querySelector('header app-appearance-toggle button')).not.toBeNull();
    expect(switchLanguage).toHaveBeenCalledExactlyOnceWith('es');
  });

  it('leaves out the language menu in single mode', async () => {
    const { loader } = await render('single');

    expect(await loader.getAllHarnesses(MatMenuHarness)).toHaveLength(0);
  });

  it('opens the menu sheet from the menu button', async () => {
    const { element, fixture } = await render();
    const button = element.querySelector<HTMLButtonElement>(
      'header button[aria-haspopup="dialog"]',
    );

    button?.click();
    await fixture.whenStable();

    expect(button?.className).toContain('md:hidden');
    expect(document.querySelector('app-landing-menu-sheet')).not.toBeNull();
    expect(overlayText()).toContain('Menu');
  });
});
