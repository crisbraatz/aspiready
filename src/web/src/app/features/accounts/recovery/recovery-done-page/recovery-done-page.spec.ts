import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';

import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { RecoveryDonePage } from './recovery-done-page';

describe('RecoveryDonePage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();

  async function render(mode = 'multi'): Promise<{
    element: HTMLElement;
    selects: () => Promise<MatSelectHarness[]>;
  }> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: LocalizationSettings, useValue: { mode: signal(mode) } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    const fixture = TestBed.createComponent(RecoveryDonePage);
    await fixture.whenStable();
    const loader = TestbedHarnessEnvironment.loader(fixture);

    return {
      element: fixture.nativeElement as HTMLElement,
      selects: () => loader.getAllHarnesses(MatSelectHarness),
    };
  }

  it('tells the person that the old credentials stop working', async () => {
    const { element } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe("You're back in");
    expect(element.textContent).toContain('Your old passkeys, codes and sessions no longer work.');
  });

  it('offers Go to Security as the only action', async () => {
    const { element } = await render();

    const links = Array.from(element.querySelectorAll('a'));

    expect(links.map((link) => link.getAttribute('href'))).toEqual(['/account/security']);
    expect(links[0].textContent.trim()).toBe('Go to Security');
  });

  it('shows the language selector in multi mode and hides it in single mode', async () => {
    expect(await (await render()).selects()).toHaveLength(1);
    TestBed.resetTestingModule();

    expect(await (await render('single')).selects()).toHaveLength(0);
  });
});
