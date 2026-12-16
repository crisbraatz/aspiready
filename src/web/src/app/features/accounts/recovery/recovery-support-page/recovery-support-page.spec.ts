import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';

import { SupportContactsResponse } from '../../../../api/generated/model';
import { ProblemCode } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import {
  SupportContactsLoader,
  SupportOutcome,
} from '../../../../shared/support-contacts/support-contacts-loader';
import { Recovery, RecoveryNotice } from '../recovery';
import { RecoverySupportPage } from './recovery-support-page';

describe('RecoverySupportPage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();
  const load = vi.fn<() => Promise<SupportOutcome>>();

  async function render(
    options: {
      outcome?: SupportOutcome;
      contacts?: SupportContactsResponse;
      notice?: RecoveryNotice;
      problemCode?: ProblemCode;
      mode?: string;
    } = {},
  ): Promise<{ loader: HarnessLoader; element: HTMLElement }> {
    load.mockResolvedValue(options.outcome ?? 'ready');
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: Recovery,
          useValue: { takeNotice: () => options.notice ?? null },
        },
        {
          provide: SupportContactsLoader,
          useValue: {
            load,
            contacts: signal(
              options.contacts ?? { email: 'help@example.org', link: null, message: null },
            ),
            problemCode: signal(options.problemCode ?? 'problem.generic'),
          },
        },
        { provide: LocalizationSettings, useValue: { mode: signal(options.mode ?? 'multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    const fixture = TestBed.createComponent(RecoverySupportPage);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
    };
  }

  it('shows the title and the configured contacts', async () => {
    const { element } = await render({
      contacts: { email: 'help@example.org', link: null, message: 'We answer within a day.' },
    });

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Contact support');
    expect(element.textContent).toContain('We answer within a day.');
    expect(element.querySelector('a[href="mailto:help@example.org"]')).not.toBeNull();
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('shows the fallback when nothing is configured', async () => {
    const { element } = await render({ contacts: { email: null, link: null, message: null } });

    expect(element.textContent).toContain('Contact the administrator of this installation.');
  });

  it('shows the notice left after the attempts ran out', async () => {
    const { element } = await render({ notice: 'attemptsExhausted' });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Too many wrong attempts. Contact support to get back into your account.',
    );
  });

  it('shows no notice when the person opens the screen from the proof step', async () => {
    const { element } = await render();

    expect(element.querySelector('section [role="status"]')).toBeNull();
  });

  it('offers a link back to the sign-in', async () => {
    const { element } = await render();

    expect(element.querySelector('a[href="/sign-in"]')?.textContent.trim()).toBe('Back to sign in');
  });

  it('shows the problem and lets the person try again when the contacts cannot be loaded', async () => {
    const { loader, element } = await render({
      outcome: 'unavailable',
      problemCode: 'rateLimit.unavailable',
    });

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'The service is unavailable right now. Try again soon.',
    );
    load.mockResolvedValue('ready');
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Try again' }))).click();

    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(element.querySelector('a[href^="mailto:"]')).not.toBeNull();
  });

  it('switches language through the preference', async () => {
    const { loader } = await render();

    const select = await loader.getHarness(MatSelectHarness);
    await select.clickOptions({ text: 'Español' });

    expect(switchLanguage).toHaveBeenCalledWith('es');
  });

  it('hides the language selector in single mode', async () => {
    const { loader } = await render({ mode: 'single' });

    expect(await loader.getAllHarnesses(MatSelectHarness)).toHaveLength(0);
  });
});
