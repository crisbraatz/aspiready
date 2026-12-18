import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter, Router } from '@angular/router';
import { beforeEach, describe, expect, it, type MockInstance, vi } from 'vitest';

import { TotpEnrollmentResponse } from '../../../../api/generated/model';
import { PRODUCT_NAME } from '../../../../core/brand/product-name';
import { ProblemCode } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { FinishFailure, Recovery } from '../recovery';
import { RecoveryTotpStep, TotpConfirmOutcome, TotpStartOutcome } from '../recovery-totp-step';
import { RecoveryTotpPage } from './recovery-totp-page';

const enrollment: TotpEnrollmentResponse = {
  qrCode: 'data:image/svg+xml;base64,AAAA',
  manualKey: 'ABCD EFGH IJKL MNOP',
  issuer: PRODUCT_NAME.display,
  accountLabel: 'ana@example.org',
};

describe('RecoveryTotpPage', () => {
  const startTotp = vi.fn<() => Promise<TotpStartOutcome>>();
  const confirmTotp = vi.fn<(code: string) => Promise<TotpConfirmOutcome>>();
  const finish = vi.fn<() => Promise<FinishFailure | null>>();
  const cancelToSignIn = vi.fn<() => Promise<void>>();
  const clear = vi.fn<() => void>();
  const switchLanguage = vi.fn<(code: string) => void>();

  beforeEach(() => {
    startTotp.mockReset();
    confirmTotp.mockReset();
    finish.mockReset();
    cancelToSignIn.mockReset().mockResolvedValue();
    clear.mockReset();
    switchLanguage.mockReset();
  });

  async function render(
    options: {
      confirmed?: boolean;
      start?: TotpStartOutcome;
      attempts?: number | null;
      problemCode?: ProblemCode;
      retryAfterSeconds?: number | null;
      mode?: 'single' | 'multi';
    } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    fixture: ComponentFixture<RecoveryTotpPage>;
    enrollmentSignal: WritableSignal<TotpEnrollmentResponse | null>;
    confirmedSignal: WritableSignal<boolean>;
    navigate: MockInstance<Router['navigate']>;
  }> {
    const enrollmentSignal = signal<TotpEnrollmentResponse | null>(null);
    const confirmedSignal = signal(options.confirmed ?? false);
    startTotp.mockImplementation(() => {
      const outcome = options.start ?? 'started';

      if (outcome === 'started') {
        enrollmentSignal.set(enrollment);
      }

      return Promise.resolve(outcome);
    });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: Recovery,
          useValue: {
            finish,
            cancelToSignIn,
            totpConfirmed: confirmedSignal,
            retryAfterSeconds: signal(options.retryAfterSeconds ?? null),
            problemCode: signal(options.problemCode ?? 'problem.generic'),
          },
        },
        {
          provide: RecoveryTotpStep,
          useValue: {
            start: startTotp,
            confirm: confirmTotp,
            clear,
            enrollment: enrollmentSignal,
            attemptsRemaining: signal(options.attempts ?? null),
          },
        },
        { provide: LocalizationSettings, useValue: { mode: signal(options.mode ?? 'multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(RecoveryTotpPage);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      fixture,
      enrollmentSignal,
      confirmedSignal,
      navigate,
    };
  }

  async function confirm(loader: HarnessLoader, code: string): Promise<void> {
    await (await loader.getHarness(MatInputHarness)).setValue(code);
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Continue' }))).click();
  }

  async function errorsOf(loader: HarnessLoader): Promise<string[]> {
    return (await loader.getHarness(MatFormFieldHarness)).getTextErrors();
  }

  it('starts a new secret and shows the QR code, the key and the code field in step 2 of 3', async () => {
    const { element } = await render();

    expect(startTotp).toHaveBeenCalledOnce();
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Set up two-step verification');
    expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 2 of 3');
    expect(element.querySelector('app-totp-enrollment-details img')?.getAttribute('src')).toBe(
      enrollment.qrCode,
    );
    expect(element.textContent).toContain('Account: ana@example.org');
    expect(element.textContent).toContain(
      'Scan the code with your authenticator app, then enter the code it shows.',
    );
  });

  it('asks for the code with the one-time-code hint and no errors before a submit', async () => {
    const { loader } = await render();

    const input = await loader.getHarness(MatInputHarness);
    const host = await input.host();

    expect(await host.getAttribute('inputmode')).toBe('numeric');
    expect(await host.getAttribute('autocomplete')).toBe('one-time-code');
    expect(await errorsOf(loader)).toEqual([]);
  });

  it('shows the format problem after a submit and sends nothing', async () => {
    const { loader } = await render();

    await confirm(loader, '12');

    expect(await errorsOf(loader)).toEqual(['Enter the 6‑digit code from your authenticator app.']);
    expect(confirmTotp).not.toHaveBeenCalled();
  });

  it('confirms the code, shows the confirmed state and moves focus to the heading', async () => {
    const { loader, element, enrollmentSignal, confirmedSignal, fixture } = await render();
    confirmTotp.mockImplementation(() => {
      confirmedSignal.set(true);
      enrollmentSignal.set(null);

      return Promise.resolve('confirmed');
    });

    await confirm(loader, '123 456');
    await fixture.whenStable();

    expect(confirmTotp).toHaveBeenCalledExactlyOnceWith('123 456');
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Code confirmed');
    expect(
      await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Finish recovery' })),
    ).toHaveLength(1);
    expect(document.activeElement).toBe(element.querySelector('h1'));
  });

  it('shows the attempts left after a wrong code and focuses the field', async () => {
    confirmTotp.mockResolvedValue('wrong');
    const { loader, element } = await render({ attempts: 3 });

    await confirm(loader, '123456');

    expect(await errorsOf(loader)).toEqual([
      "That code isn't valid. Check your authenticator app and try again.",
    ]);
    expect(element.querySelector('form [role="status"]')?.textContent.trim()).toBe(
      '3 attempts left',
    );
    expect(await (await loader.getHarness(MatInputHarness)).isFocused()).toBe(true);
  });

  it('shows the format problem when the server finds the code malformed', async () => {
    confirmTotp.mockResolvedValue('format');
    const { loader } = await render();

    await confirm(loader, '123456');

    expect(await errorsOf(loader)).toEqual(['Enter the 6‑digit code from your authenticator app.']);
  });

  it('starts over with a new secret when the attempts run out', async () => {
    confirmTotp.mockResolvedValue('exhausted');
    const { loader, element } = await render();

    await confirm(loader, '123456');

    expect(startTotp).toHaveBeenCalledTimes(2);
    expect(element.textContent).toContain(
      'Too many wrong codes. We made a new key. Scan it again.',
    );
    expect(await loader.getHarness(MatInputHarness).then((input) => input.getValue())).toBe('');
  });

  it('returns to the passkey step when the account does not need a new secret', async () => {
    const { navigate } = await render({ start: 'notRequired' });

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery', 'session', 'passkey']);
  });

  it('returns to the e-mail step when the recovery expired while starting', async () => {
    const { navigate } = await render({ start: 'invalid' });

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery']);
  });

  it('returns to the e-mail step when the recovery expired while confirming', async () => {
    confirmTotp.mockResolvedValue('invalid');
    const { loader, navigate } = await render();

    await confirm(loader, '123456');

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery']);
  });

  it('shows the service message and lets the person try again when the secret cannot be started', async () => {
    const { loader, element } = await render({
      start: 'unavailable',
      problemCode: 'rateLimit.unavailable',
    });

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'The service is unavailable right now. Try again soon.',
    );
    startTotp.mockImplementation(() => Promise.resolve('started'));
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Try again' }))).click();

    expect(startTotp).toHaveBeenCalledTimes(2);
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('shows the confirmed state without asking for a new secret when the code was confirmed before', async () => {
    const { loader, element } = await render({ confirmed: true });

    expect(startTotp).not.toHaveBeenCalled();
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Code confirmed');
    expect(element.textContent).toContain('Your authenticator app is ready.');
    expect(await loader.getAllHarnesses(MatInputHarness)).toHaveLength(0);
    expect(
      await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Finish recovery' })),
    ).toHaveLength(1);
  });

  it('finishes the recovery', async () => {
    finish.mockResolvedValue(null);
    const { loader } = await render({ confirmed: true });

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Finish recovery' }))).click();

    expect(finish).toHaveBeenCalledOnce();
  });

  it('says what is missing when the recovery is incomplete', async () => {
    finish.mockResolvedValue('incomplete');
    const { loader, element } = await render({ confirmed: true });

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Finish recovery' }))).click();

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Finish the earlier steps before completing your recovery.',
    );
  });

  it('counts down when finishing is rate limited and allows trying again when the wait ends', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    finish.mockResolvedValue('rateLimited');
    const { loader, element } = await render({ confirmed: true, retryAfterSeconds: 2 });

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Finish recovery' }))).click();
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Finish recovery' }));

    expect(element.querySelector('app-rate-limit-notice time')?.textContent).toBe('0:02');
    expect(await button.isDisabled()).toBe(true);
    await vi.advanceTimersByTimeAsync(2100);

    expect(await button.isDisabled()).toBe(false);
    vi.useRealTimers();
  });

  it('starts the enrollment again when a rate limited start is allowed to retry', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const { enrollmentSignal, fixture } = await render({
      start: 'rateLimited',
      retryAfterSeconds: 2,
    });
    startTotp.mockImplementation(() => {
      enrollmentSignal.set(enrollment);

      return Promise.resolve('started');
    });

    expect(startTotp).toHaveBeenCalledOnce();
    await vi.advanceTimersByTimeAsync(2100);
    await fixture.whenStable();

    expect(startTotp).toHaveBeenCalledTimes(2);
    expect(enrollmentSignal()).toBe(enrollment);
    vi.useRealTimers();
  });

  it('cancels the recovery and goes back to the sign-in', async () => {
    const { loader } = await render();

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Cancel' }))).click();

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

  it('clears the secret from memory when the page is destroyed', async () => {
    const { fixture } = await render();

    fixture.destroy();

    expect(clear).toHaveBeenCalledOnce();
  });
});
