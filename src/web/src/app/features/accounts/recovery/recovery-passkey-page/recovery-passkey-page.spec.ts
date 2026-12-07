import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter, Router } from '@angular/router';
import { beforeEach, describe, expect, it, type MockInstance, vi } from 'vitest';

import { ProblemCode } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { FinishFailure, PasskeyOutcome, Recovery } from '../recovery';
import { RecoveryPasskeyPage } from './recovery-passkey-page';

describe('RecoveryPasskeyPage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();
  const preparePasskey = vi.fn<() => void>();
  const createPasskey = vi.fn<() => Promise<PasskeyOutcome>>();
  const finish = vi.fn<() => Promise<FinishFailure | null>>();
  const cancelToSignIn = vi.fn<() => Promise<void>>();

  beforeEach(() => {
    preparePasskey.mockReset();
    createPasskey.mockReset();
    finish.mockReset();
    cancelToSignIn.mockReset().mockResolvedValue();
  });

  async function render(
    options: {
      registered?: boolean;
      totpRequired?: boolean;
      problemCode?: ProblemCode;
      retryAfterSeconds?: number | null;
      mode?: string;
    } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    fixture: ComponentFixture<RecoveryPasskeyPage>;
    registered: WritableSignal<boolean>;
    navigate: MockInstance<Router['navigate']>;
  }> {
    const registered = signal(options.registered ?? false);
    createPasskey.mockImplementation(() => {
      registered.set(true);

      return Promise.resolve('created');
    });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: Recovery,
          useValue: {
            preparePasskey,
            createPasskey,
            finish,
            cancelToSignIn,
            passkeyRegistered: registered,
            totpRequired: signal(options.totpRequired ?? false),
            retryAfterSeconds: signal(options.retryAfterSeconds ?? null),
            problemCode: signal(options.problemCode ?? 'problem.generic'),
          },
        },
        { provide: LocalizationSettings, useValue: { mode: signal(options.mode ?? 'multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(RecoveryPasskeyPage);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      fixture,
      registered,
      navigate,
    };
  }

  function press(loader: HarnessLoader, text: string): Promise<void> {
    return loader.getHarness(MatButtonHarness.with({ text })).then((button) => button.click());
  }

  it('explains that the old passkeys stop working and prepares the options', async () => {
    const { element } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Create a new passkey');
    expect(element.textContent).toContain(
      'Your old passkeys stop working when you finish. Finish within 15 minutes.',
    );
    expect(preparePasskey).toHaveBeenCalledOnce();
  });

  it.each([
    [false, 'Step 1 of 2'],
    [true, 'Step 1 of 3'],
  ])('counts the steps when the account needs TOTP is %s', async (totpRequired, caption) => {
    const { element } = await render({ totpRequired });

    expect(element.querySelector('app-step-progress')?.textContent).toContain(caption);
  });

  it('shows Passkey created and offers Finish recovery after creating a passkey without TOTP', async () => {
    const { loader, element } = await render();

    await press(loader, 'Create passkey');

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Passkey created');
    expect(
      await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Create passkey' })),
    ).toHaveLength(0);
    expect(
      await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Finish recovery' })),
    ).toHaveLength(1);
  });

  it('moves focus to the heading once the passkey is created', async () => {
    const { loader, element, fixture } = await render();

    await press(loader, 'Create passkey');
    await fixture.whenStable();

    expect(document.activeElement).toBe(element.querySelector('h1'));
  });

  it('offers Continue instead of Finish recovery when the account needs TOTP', async () => {
    const { loader } = await render({ totpRequired: true });

    await press(loader, 'Create passkey');

    expect(await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Continue' }))).toHaveLength(
      1,
    );
    expect(
      await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Finish recovery' })),
    ).toHaveLength(0);
  });

  it('opens the authenticator step from Continue', async () => {
    const { loader, navigate } = await render({ registered: true, totpRequired: true });

    await press(loader, 'Continue');

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery', 'session', 'totp']);
  });

  it('shows the created state at once when the passkey already exists and prepares nothing', async () => {
    const { element } = await render({ registered: true });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Passkey created');
    expect(preparePasskey).not.toHaveBeenCalled();
  });

  it.each([
    ['cancelled', 'Passkey creation was cancelled. Nothing was changed. Try again when ready.'],
    ['failed', "We couldn't create your new passkey. Try again."],
    ['unsupported', "This browser can't use passkeys. Use a current browser or device."],
  ] as const)(
    'shows the message when creating the passkey ends as %s',
    async (outcome, message) => {
      const { loader, element, registered } = await render();
      createPasskey.mockResolvedValue(outcome);

      await press(loader, 'Create passkey');

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(message);
      expect(registered()).toBe(false);
      expect(
        await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Create passkey' })),
      ).toHaveLength(1);
    },
  );

  it('shows the service message when the service is unavailable', async () => {
    const { loader, element } = await render({ problemCode: 'rateLimit.unavailable' });
    createPasskey.mockResolvedValue('unavailable');

    await press(loader, 'Create passkey');

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'The service is unavailable right now. Try again soon.',
    );
  });

  it('shows a rate limit notice and allows trying again when the wait ends', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const { loader, element } = await render({ retryAfterSeconds: 2 });
    createPasskey.mockResolvedValue('rateLimited');

    await press(loader, 'Create passkey');
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Create passkey' }));

    expect(element.querySelector('app-rate-limit-notice time')?.textContent).toBe('0:02');
    expect(await button.isDisabled()).toBe(true);
    await vi.advanceTimersByTimeAsync(2100);

    expect(element.querySelector('app-rate-limit-notice')).toBeNull();
    expect(await button.isDisabled()).toBe(false);
    vi.useRealTimers();
  });

  it('returns to the e-mail step when the recovery expired', async () => {
    const { loader, navigate } = await render();
    createPasskey.mockResolvedValue('invalid');

    await press(loader, 'Create passkey');

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery']);
  });

  it('finishes the recovery', async () => {
    finish.mockResolvedValue(null);
    const { loader } = await render({ registered: true });

    await press(loader, 'Finish recovery');

    expect(finish).toHaveBeenCalledOnce();
  });

  it('says what is missing when the recovery is incomplete', async () => {
    finish.mockResolvedValue('incomplete');
    const { loader, element } = await render({ registered: true });

    await press(loader, 'Finish recovery');

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Finish the earlier steps before completing your recovery.',
    );
  });

  it('shows the problem message when finishing fails', async () => {
    finish.mockResolvedValue('error');
    const { loader, element } = await render({ registered: true });

    await press(loader, 'Finish recovery');

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Something went wrong. Try again.',
    );
  });

  it('cancels the recovery and goes back to the sign-in', async () => {
    const { loader } = await render();

    await press(loader, 'Cancel');

    expect(cancelToSignIn).toHaveBeenCalledOnce();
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
