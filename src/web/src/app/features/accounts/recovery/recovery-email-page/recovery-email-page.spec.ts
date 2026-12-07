import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, describe, expect, it, type MockInstance, vi } from 'vitest';

import { ProblemCode } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { Recovery, RecoveryNotice, StartOutcome } from '../recovery';
import { RecoveryEmailPage } from './recovery-email-page';

describe('RecoveryEmailPage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();
  const start = vi.fn<(email: string) => Promise<StartOutcome>>();

  afterEach(() => {
    vi.useRealTimers();
  });

  async function render(
    options: {
      notice?: RecoveryNotice;
      problemCode?: ProblemCode;
      retryAfterSeconds?: number | null;
      mode?: string;
      fakeTimers?: boolean;
    } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    fixture: ComponentFixture<RecoveryEmailPage>;
    navigate: MockInstance<Router['navigate']>;
  }> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: Recovery,
          useValue: {
            start,
            takeNotice: () => options.notice ?? null,
            retryAfterSeconds: signal(options.retryAfterSeconds ?? null),
            problemCode: signal(options.problemCode ?? 'problem.generic'),
          },
        },
        { provide: LocalizationSettings, useValue: { mode: signal(options.mode ?? 'multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(RecoveryEmailPage);
    await (options.fakeTimers === true ? vi.advanceTimersByTimeAsync(20) : fixture.whenStable());

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      fixture,
      navigate,
    };
  }

  async function sendCode(loader: HarnessLoader, email: string): Promise<void> {
    await (await loader.getHarness(MatInputHarness)).setValue(email);
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Send code' }))).click();
  }

  async function errorsOf(loader: HarnessLoader): Promise<string[]> {
    return (await loader.getHarness(MatFormFieldHarness)).getTextErrors();
  }

  it('asks for the e-mail and explains that a code is sent when the address has an account', async () => {
    const { element, loader } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Recover your account');
    expect(element.textContent).toContain(
      "Enter the e-mail of your account. If it belongs to an account, we'll send a code.",
    );
    const host = await (await loader.getHarness(MatInputHarness)).host();
    expect(await host.getAttribute('type')).toBe('email');
    expect(await host.getAttribute('autocomplete')).toBe('email');
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('offers a link back to the sign-in', async () => {
    const { element } = await render();

    expect(element.querySelector('a[href="/sign-in"]')?.textContent.trim()).toBe('Back to sign in');
  });

  it('sends the trimmed address and opens the proof step', async () => {
    start.mockResolvedValue('sent');
    const { loader, navigate } = await render();

    await sendCode(loader, '  ana@example.org ');

    expect(start).toHaveBeenCalledExactlyOnceWith('ana@example.org');
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery', 'proof']);
  });

  it.each(['', 'ana', 'ana@', '@example.org', 'ana@@example.org', `${'a'.repeat(251)}@x.org`])(
    'does not send %j and shows the e-mail problem after the attempt',
    async (email) => {
      start.mockClear();
      const { loader, navigate } = await render();
      expect(await errorsOf(loader)).toEqual([]);

      await sendCode(loader, email);

      expect(await errorsOf(loader)).toEqual(['Enter a valid e-mail address.']);
      expect(start).not.toHaveBeenCalled();
      expect(navigate).not.toHaveBeenCalled();
    },
  );

  it('shows the e-mail problem when the server finds the address malformed', async () => {
    start.mockResolvedValue('format');
    const { loader, navigate } = await render();

    await sendCode(loader, 'ana@example.org');

    expect(await errorsOf(loader)).toEqual(['Enter a valid e-mail address.']);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('shows the notice of an expired recovery', async () => {
    const { element } = await render({ notice: 'expired' });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Your recovery expired. Start again.',
    );
  });

  it('shows the notice left after the attempts ran out', async () => {
    const { element } = await render({ notice: 'attemptsExhausted' });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Too many wrong attempts. Contact support to get back into your account.',
    );
  });

  it('shows the service message left by an unreadable recovery', async () => {
    const { element } = await render({
      notice: 'unavailable',
      problemCode: 'rateLimit.unavailable',
    });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'The service is unavailable right now. Try again soon.',
    );
  });

  it('shows the service message when the service is unavailable', async () => {
    start.mockResolvedValue('unavailable');
    const { loader, element } = await render({ problemCode: 'rateLimit.unavailable' });

    await sendCode(loader, 'ana@example.org');

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'The service is unavailable right now. Try again soon.',
    );
  });

  it('shows the problem message of any other failure', async () => {
    start.mockResolvedValue('error');
    const { loader, element } = await render();

    await sendCode(loader, 'ana@example.org');

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Something went wrong. Try again.',
    );
  });

  it('counts down when rate limited, disables the button and enables it when the wait ends', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    start.mockResolvedValue('rateLimited');
    const { loader, element } = await render({ retryAfterSeconds: 2, fakeTimers: true });
    await sendCode(loader, 'ana@example.org');
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Send code' }));

    expect(element.querySelector('app-rate-limit-notice time')?.textContent).toBe('0:02');
    expect(await button.isDisabled()).toBe(true);
    await vi.advanceTimersByTimeAsync(2100);

    expect(element.querySelector('app-rate-limit-notice')).toBeNull();
    expect(await button.isDisabled()).toBe(false);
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
