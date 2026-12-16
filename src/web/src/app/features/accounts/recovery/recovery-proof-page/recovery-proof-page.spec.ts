import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, type MockInstance, vi } from 'vitest';

import { ProblemCode } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { ProofOutcome, Recovery, ResendOutcome } from '../recovery';
import { RecoveryProofPage } from './recovery-proof-page';

const startedAt = new Date('2026-12-05T10:00:00Z');
const validKey = ['ABCD', 'EFGH', 'JKMN', 'PQRS', 'TVWX', 'YZ01', '2345', '6789']
  .join('-')
  .toLowerCase();

describe('RecoveryProofPage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();
  const verifyProof = vi.fn<(code: string, recoveryKey: string) => Promise<ProofOutcome>>();
  const resend = vi.fn<() => Promise<ResendOutcome>>();

  beforeEach(() => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    vi.setSystemTime(startedAt);
    verifyProof.mockReset();
    resend.mockReset();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  async function render(
    options: {
      resendInSeconds?: number | null;
      attempts?: number | null;
      problemCode?: ProblemCode;
      retryAfterSeconds?: number | null;
      mode?: string;
    } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    fixture: ComponentFixture<RecoveryProofPage>;
    resendAvailableAt: WritableSignal<Date | null>;
    navigate: MockInstance<Router['navigate']>;
  }> {
    const resendInSeconds = options.resendInSeconds === undefined ? 60 : options.resendInSeconds;
    const resendAvailableAt = signal(
      resendInSeconds === null ? null : new Date(startedAt.getTime() + resendInSeconds * 1000),
    );
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: Recovery,
          useValue: {
            verifyProof,
            resend,
            resendAvailableAt,
            attemptsRemaining: signal(options.attempts === undefined ? null : options.attempts),
            retryAfterSeconds: signal(options.retryAfterSeconds ?? null),
            problemCode: signal(options.problemCode ?? 'problem.generic'),
          },
        },
        { provide: LocalizationSettings, useValue: { mode: signal(options.mode ?? 'multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(RecoveryProofPage);
    await vi.advanceTimersByTimeAsync(20);

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      fixture,
      resendAvailableAt,
      navigate,
    };
  }

  async function fill(loader: HarnessLoader, code: string, key: string): Promise<void> {
    const [codeInput, keyInput] = await loader.getAllHarnesses(MatInputHarness);
    await codeInput.setValue(code);
    await keyInput.setValue(key);
  }

  async function submit(loader: HarnessLoader, code = '123456', key = validKey): Promise<void> {
    await fill(loader, code, key);
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Continue' }))).click();
  }

  function resendButton(loader: HarnessLoader): Promise<MatButtonHarness> {
    return loader.getHarness(MatButtonHarness.with({ text: /^Send a new code/u }));
  }

  function errorTexts(element: HTMLElement): string[] {
    return Array.from(element.querySelectorAll('mat-error')).map((error) =>
      error.textContent.trim(),
    );
  }

  it('asks for the code and the key on one screen', async () => {
    const { element, loader } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Enter your code and key');
    expect(element.textContent).toContain(
      'If the address belongs to an account, a 6‑digit code is on its way. It expires in 15 minutes.',
    );
    const [codeInput, keyInput] = await loader.getAllHarnesses(MatInputHarness);
    const code = await codeInput.host();
    const key = await keyInput.host();
    expect(await code.getAttribute('inputmode')).toBe('numeric');
    expect(await code.getAttribute('autocomplete')).toBe('one-time-code');
    expect(await key.getAttribute('autocapitalize')).toBe('characters');
    expect(await key.getAttribute('autocomplete')).toBe('off');
    expect(await key.getAttribute('spellcheck')).toBe('false');
    expect(element.textContent).toContain('Hyphens and spaces are optional');
  });

  it('uses the monospace face for the two fields only', async () => {
    const { element } = await render();

    const fields = Array.from(element.querySelectorAll('form mat-form-field'));

    expect(fields).toHaveLength(2);
    expect(fields.every((field) => field.classList.contains('code-field'))).toBe(true);
    expect(element.querySelector('h1')?.classList).not.toContain('font-mono');
  });

  it('sets the long key without tracking and at a smaller size so 32 characters fit at 390 px', async () => {
    const { element } = await render();

    const [codeField, keyField] = Array.from(element.querySelectorAll('form mat-form-field'));

    expect(codeField.className).not.toContain('tracking:0]');
    expect(keyField.className).toContain('--mat-form-field-container-text-tracking:0]!');
    expect(keyField.className).toContain('--mat-form-field-container-text-size:14px');
  });

  it('shows no attempts line until a proof failed', async () => {
    const { element } = await render({ attempts: 3 });

    expect(element.querySelector('form [role="status"]')?.textContent.trim()).toBe('');
  });

  it('ties the wrong proof message to the code field while it shows', async () => {
    verifyProof.mockResolvedValue('wrong');
    const { loader, element, fixture } = await render({ attempts: 4 });
    const [codeInput] = await loader.getAllHarnesses(MatInputHarness);
    expect(await (await codeInput.host()).getAttribute('aria-describedby')).toBeNull();

    await submit(loader);
    fixture.detectChanges();

    const message = element.querySelector('[role="alert"]');
    expect(message?.id).toBe('recovery-proof-rejection');
    expect(await (await codeInput.host()).getAttribute('aria-describedby')).toContain(
      'recovery-proof-rejection',
    );
  });

  it('does not show format errors before a submit was tried', async () => {
    const { loader, element } = await render();

    await fill(loader, '12', 'AB');

    expect(errorTexts(element)).toEqual([]);
  });

  it('shows both format errors after a submit and sends nothing', async () => {
    const { loader, element } = await render();

    await submit(loader, '12', 'AB');

    expect(errorTexts(element)).toEqual([
      'Enter the 6‑digit code from your e-mail.',
      'Enter all 32 characters of your recovery key.',
    ]);
    expect(verifyProof).not.toHaveBeenCalled();
  });

  it('sends the code without spaces and the key without hyphens, in upper case', async () => {
    verifyProof.mockResolvedValue('accepted');
    const { loader } = await render();

    await submit(loader, '123 456', validKey);

    expect(verifyProof).toHaveBeenCalledExactlyOnceWith(
      '123456',
      'ABCDEFGHJKMNPQRSTVWXYZ0123456789',
    );
  });

  it('opens the new passkey step when the proof is accepted', async () => {
    verifyProof.mockResolvedValue('accepted');
    const { loader, navigate } = await render();

    await submit(loader);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery', 'session', 'passkey']);
  });

  it('shows one generic message with the attempts left after a wrong proof, and focuses the code', async () => {
    verifyProof.mockResolvedValue('wrong');
    const { loader, element, fixture } = await render({ attempts: 4 });

    await submit(loader);
    fixture.detectChanges();

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'The code or the recovery key is incorrect.',
    );
    expect(element.querySelector('form [role="status"]')?.textContent.trim()).toBe(
      '4 attempts left',
    );
    expect(errorTexts(element)).toEqual([]);
    const [codeInput] = await loader.getAllHarnesses(MatInputHarness);
    expect(await codeInput.isFocused()).toBe(true);
  });

  it('uses the singular for the last attempt', async () => {
    verifyProof.mockResolvedValue('wrong');
    const { loader, element } = await render({ attempts: 1 });

    await submit(loader);

    expect(element.querySelector('form [role="status"]')?.textContent.trim()).toBe(
      '1 attempt left',
    );
  });

  it('clears the message when the proof is sent again', async () => {
    verifyProof.mockResolvedValueOnce('wrong').mockResolvedValueOnce('accepted');
    const { loader, element } = await render({ attempts: 4 });
    await submit(loader);

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Continue' }))).click();

    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('opens the support screen when the attempts run out', async () => {
    verifyProof.mockResolvedValue('exhausted');
    const { loader, navigate } = await render();

    await submit(loader);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery', 'support']);
  });

  it('returns to the e-mail step when the recovery expired', async () => {
    verifyProof.mockResolvedValue('invalid');
    const { loader, navigate } = await render();

    await submit(loader);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery']);
  });

  it.each([
    ['codeFormat', 'Enter the 6‑digit code from your e-mail.'],
    ['keyFormat', 'Enter all 32 characters of your recovery key.'],
  ] as const)('shows the field problem when the server answers %s', async (outcome, message) => {
    verifyProof.mockResolvedValue(outcome);
    const { loader, element } = await render();

    await submit(loader);

    expect(errorTexts(element)).toEqual([message]);
  });

  it('shows the service message when the service is unavailable', async () => {
    verifyProof.mockResolvedValue('unavailable');
    const { loader, element } = await render({ problemCode: 'rateLimit.unavailable' });

    await submit(loader);

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'The service is unavailable right now. Try again soon.',
    );
  });

  it('counts down when rate limited and allows trying again when the wait ends', async () => {
    verifyProof.mockResolvedValue('rateLimited');
    const { loader, element } = await render({ retryAfterSeconds: 2 });

    await submit(loader);
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Continue' }));

    expect(element.querySelector('app-rate-limit-notice time')?.textContent).toBe('0:02');
    expect(await button.isDisabled()).toBe(true);
    await vi.advanceTimersByTimeAsync(2100);

    expect(element.querySelector('app-rate-limit-notice')).toBeNull();
    expect(await button.isDisabled()).toBe(false);
  });

  it('counts down as muted text without a button and offers the button when it is available', async () => {
    const { loader, element } = await render({ resendInSeconds: 42 });

    expect(element.textContent).toContain('Send a new code in 0:42');
    expect(
      await loader.getAllHarnesses(MatButtonHarness.with({ text: /^Send a new code/u })),
    ).toHaveLength(0);
    expect(element.querySelector('.text-muted.tabular-nums')?.getAttribute('role')).toBeNull();
    await vi.advanceTimersByTimeAsync(10_000);
    expect(element.textContent).toContain('Send a new code in 0:32');
    await vi.advanceTimersByTimeAsync(32_000);

    expect(element.textContent).not.toContain('Send a new code in');
    expect(await (await resendButton(loader)).isDisabled()).toBe(false);
  });

  it('names the button by its visible text', async () => {
    const { element } = await render({ resendInSeconds: 0 });

    const button = Array.from(element.querySelectorAll('button')).find((candidate) =>
      candidate.textContent.includes('Send a new code'),
    );

    expect(button?.hasAttribute('aria-label')).toBe(false);
    expect(button?.textContent.trim()).toBe('Send a new code');
  });

  it('announces that a new code can be sent only when the countdown ends', async () => {
    const { element } = await render({ resendInSeconds: 3 });
    const statuses = (): string[] =>
      Array.from(element.querySelectorAll('section [role="status"]')).map((status) =>
        status.textContent.trim(),
      );

    expect(statuses().join('')).toBe('');
    await vi.advanceTimersByTimeAsync(2000);
    expect(statuses().join('')).toBe('');
    await vi.advanceTimersByTimeAsync(1500);

    expect(statuses()).toContain('You can send a new code now.');
  });

  it('enables the new code at once and announces nothing when it was already available', async () => {
    const { loader, element } = await render({ resendInSeconds: null });

    expect(await (await resendButton(loader)).isDisabled()).toBe(false);
    await vi.advanceTimersByTimeAsync(2000);

    expect(element.textContent).not.toContain('You can send a new code now.');
  });

  it('asks for a new code and restarts the countdown', async () => {
    resend.mockResolvedValue('sent');
    const { loader, element, resendAvailableAt } = await render({ resendInSeconds: 0 });
    resend.mockImplementation(() => {
      resendAvailableAt.set(new Date(Date.now() + 60_000));

      return Promise.resolve('sent');
    });

    await (await resendButton(loader)).click();

    expect(resend).toHaveBeenCalledOnce();
    expect(element.textContent).toContain(
      'If the address belongs to an account, a new code is on its way.',
    );
    expect(element.textContent).toMatch(/Send a new code in 1:0[01]/u);
    expect(document.activeElement).toBe(element.querySelector('input'));
  });

  it('keeps counting when a new code is requested too early', async () => {
    resend.mockResolvedValue('tooSoon');
    const { loader, element } = await render({ resendInSeconds: 0 });

    await (await resendButton(loader)).click();

    expect(element.textContent).not.toContain('a new code is on its way');
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('returns to the e-mail step when the recovery expired while asking for a new code', async () => {
    resend.mockResolvedValue('invalid');
    const { loader, navigate } = await render({ resendInSeconds: 0 });

    await (await resendButton(loader)).click();

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery']);
  });

  it('shows a rate limit notice when asking for a new code is limited', async () => {
    resend.mockResolvedValue('rateLimited');
    const { loader, element } = await render({ resendInSeconds: 0, retryAfterSeconds: 90 });

    await (await resendButton(loader)).click();

    expect(element.querySelector('app-rate-limit-notice time')?.textContent).toBe('1:30');
  });

  it("opens the support screen from I don't have my key", async () => {
    const { loader, navigate } = await render();

    await (await loader.getHarness(MatButtonHarness.with({ text: "I don't have my key" }))).click();

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery', 'support']);
  });

  it('stops the countdown timer when the page is destroyed', async () => {
    const { fixture } = await render({ resendInSeconds: 30 });
    const clear = vi.spyOn(globalThis, 'clearInterval');

    fixture.destroy();

    expect(clear).toHaveBeenCalledOnce();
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
