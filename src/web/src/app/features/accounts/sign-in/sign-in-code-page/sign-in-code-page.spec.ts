import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { afterEach, describe, expect, it, type MockInstance, vi } from 'vitest';

import { SignedInPreferences } from '../../../../core/account-preferences/signed-in-preferences';
import { ProblemCode } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { SignedInDestination } from '../../../../core/navigation/signed-in-destination';
import { ChallengeOutcome, CodeOutcome, SignIn } from '../sign-in';
import { SignInCodePage } from './sign-in-code-page';

const destination = '/organizations/0193-a';

describe('SignInCodePage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();
  const save = vi.fn<(code: string) => void>();
  const openInLanguage = vi.fn<(code: string, url: string) => void>();
  const loadChallenge = vi.fn<() => Promise<ChallengeOutcome>>();
  const verifyCode = vi.fn<(code: string) => Promise<CodeOutcome>>();
  const cancelChallenge = vi.fn<() => Promise<void>>();

  afterEach(() => {
    vi.useRealTimers();
  });

  async function render(
    options: {
      challenge?: ChallengeOutcome;
      attempts?: number | null;
      returnUrl?: string;
      problemCode?: ProblemCode;
      retryAfterSeconds?: number | null;
      fakeTimers?: boolean;
    } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    fixture: ComponentFixture<SignInCodePage>;
    attempts: WritableSignal<number | null>;
    navigate: MockInstance<Router['navigate']>;
    navigateByUrl: MockInstance<Router['navigateByUrl']>;
  }> {
    loadChallenge.mockResolvedValue(options.challenge ?? 'ready');
    const attempts = signal(options.attempts === undefined ? 5 : options.attempts);
    const queryParamMap = convertToParamMap(
      options.returnUrl === undefined ? {} : { returnUrl: options.returnUrl },
    );
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap } } },
        {
          provide: SignIn,
          useValue: {
            loadChallenge,
            verifyCode,
            cancelChallenge,
            attemptsRemaining: attempts,
            retryAfterSeconds: signal(options.retryAfterSeconds ?? null),
            problemCode: signal(options.problemCode ?? 'problem.generic'),
          },
        },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage, save, openInLanguage } },
        {
          provide: SignedInDestination,
          useValue: {
            resolve: (returnUrl: string | null) => Promise.resolve(returnUrl ?? destination),
          },
        },
      ],
    });
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(SignInCodePage);
    await (options.fakeTimers === true ? vi.advanceTimersByTimeAsync(20) : fixture.whenStable());

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      fixture,
      attempts,
      navigate,
      navigateByUrl,
    };
  }

  async function verify(loader: HarnessLoader, code: string): Promise<void> {
    const input = await loader.getHarness(MatInputHarness);
    await input.setValue(code);
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Verify' }))).click();
  }

  async function errorsOf(loader: HarnessLoader): Promise<string[]> {
    return (await loader.getHarness(MatFormFieldHarness)).getTextErrors();
  }

  it('asks for the code and shows the attempts that remain', async () => {
    const { element, loader } = await render({ attempts: 3 });

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Enter your code');
    expect(element.textContent).toContain('Open your authenticator app and type the 6‑digit code.');
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('3 attempts left');
    const input = await loader.getHarness(MatInputHarness);
    const host = await input.host();
    expect(await host.getAttribute('inputmode')).toBe('numeric');
    expect(await host.getAttribute('autocomplete')).toBe('one-time-code');
  });

  it('uses the singular for the last attempt', async () => {
    const { element } = await render({ attempts: 1 });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('1 attempt left');
  });

  it('keeps the attempts region empty until the server tells how many remain', async () => {
    const { element } = await render({ attempts: null });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('');
  });

  it('returns to the passkey step with a notice when the sign-in step is gone', async () => {
    const { navigate } = await render({ challenge: 'invalid', returnUrl: '/account/security' });

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in'], {
      queryParams: { returnUrl: '/account/security' },
      replaceUrl: true,
    });
  });

  it('shows the problem when the sign-in step cannot be read', async () => {
    const { element } = await render({
      challenge: 'unavailable',
      problemCode: 'rateLimit.unavailable',
    });

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'The service is unavailable right now. Try again soon.',
    );
  });

  it('signs in with the code and lands on the signed-in destination', async () => {
    verifyCode.mockResolvedValue('signedIn');
    const { loader, navigateByUrl } = await render();

    await verify(loader, '123456');

    expect(verifyCode).toHaveBeenCalledWith('123456');
    expect(navigateByUrl).toHaveBeenCalledExactlyOnceWith(destination);
  });

  it('loads the return URL in the account language when it differs from the running one', async () => {
    verifyCode.mockResolvedValue('signedIn');
    const { loader, navigateByUrl } = await render({ returnUrl: '/account/security?tab=1' });
    TestBed.inject(SignedInPreferences).remember({ language: 'pt-BR', appearance: 'Light' });

    await verify(loader, '123456');

    expect(openInLanguage).toHaveBeenCalledExactlyOnceWith('pt-BR', '/account/security?tab=1');
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  it('lands on the validated return URL', async () => {
    verifyCode.mockResolvedValue('signedIn');
    const { loader, navigateByUrl } = await render({ returnUrl: '/account/security?tab=1' });

    await verify(loader, '123456');

    expect(navigateByUrl).toHaveBeenCalledExactlyOnceWith('/account/security?tab=1');
  });

  it('ignores a return URL that is not a local path', async () => {
    verifyCode.mockResolvedValue('signedIn');
    const { loader, navigateByUrl } = await render({ returnUrl: '//evil.test' });

    await verify(loader, '123456');

    expect(navigateByUrl).toHaveBeenCalledExactlyOnceWith(destination);
  });

  it('removes spaces before sending the code', async () => {
    verifyCode.mockResolvedValue('signedIn');
    const { loader } = await render();

    await verify(loader, '123 45');
    expect(verifyCode).not.toHaveBeenCalledWith('123 45');
    expect(await errorsOf(loader)).toEqual(['Enter the 6‑digit code from your authenticator app.']);
  });

  it.each(['', '12345', 'abcdef'])('does not send the code %j', async (code) => {
    verifyCode.mockClear();
    const { loader } = await render();

    await verify(loader, code);

    expect(verifyCode).not.toHaveBeenCalled();
    expect(await errorsOf(loader)).toEqual(['Enter the 6‑digit code from your authenticator app.']);
  });

  it('shows a wrong code with the attempts left and clears the error when typing again', async () => {
    verifyCode.mockImplementation(() => Promise.resolve('wrong'));
    const { loader, element, attempts } = await render({ attempts: 5 });

    attempts.set(4);
    await verify(loader, '000000');

    expect(await errorsOf(loader)).toEqual([
      "That code isn't valid. Check your authenticator app and try again.",
    ]);
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('4 attempts left');
    const input = await loader.getHarness(MatInputHarness);
    await input.setValue('000001');

    expect(await errorsOf(loader)).toEqual([]);
  });

  it('puts the focus back in the field after a wrong code', async () => {
    verifyCode.mockResolvedValue('wrong');
    const { loader } = await render();

    await verify(loader, '000000');

    const input = await loader.getHarness(MatInputHarness);
    expect(await (await input.host()).isFocused()).toBe(true);
  });

  it('shows a server-side format problem as the field error', async () => {
    verifyCode.mockResolvedValue('format');
    const { loader } = await render();

    await verify(loader, '000000');

    expect(await errorsOf(loader)).toEqual(['Enter the 6‑digit code from your authenticator app.']);
  });

  it.each(['exhausted', 'invalid'] as const)(
    'returns to the passkey step after %s',
    async (outcome) => {
      verifyCode.mockResolvedValue(outcome);
      const { loader, navigate } = await render();

      await verify(loader, '000000');

      expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in'], {
        queryParams: {},
        replaceUrl: true,
      });
    },
  );

  it('shows the service message and lets the person try again', async () => {
    verifyCode.mockResolvedValue('error');
    const { loader, element } = await render({ problemCode: 'antiforgery.invalid' });

    await verify(loader, '000000');

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Your session check failed. Reload the page and try again.',
    );
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Verify' }));
    expect(await button.isDisabled()).toBe(false);
  });

  it('counts down when rate limited and allows another try when the wait ends', async () => {
    vi.useFakeTimers();
    verifyCode.mockResolvedValue('rateLimited');
    const { element } = await render({ retryAfterSeconds: 3, fakeTimers: true });
    const input = element.querySelector('input');
    const verifyButton = element.querySelector<HTMLButtonElement>('button[type="submit"]');

    if (input === null || verifyButton === null) {
      throw new Error('The code form was not rendered');
    }

    input.value = '123456';
    input.dispatchEvent(new Event('input'));
    verifyButton.click();
    await vi.advanceTimersByTimeAsync(20);

    expect(element.querySelector('app-rate-limit-notice time')?.textContent).toBe('0:03');
    expect(verifyButton.getAttribute('aria-disabled')).toBe('true');

    await vi.advanceTimersByTimeAsync(3000);
    await vi.advanceTimersByTimeAsync(20);

    expect(element.querySelector('app-rate-limit-notice')).toBeNull();
    expect(verifyButton.getAttribute('aria-disabled')).not.toBe('true');
  });

  it('goes back to the passkey step and cancels the challenge', async () => {
    cancelChallenge.mockResolvedValue();
    const { loader, navigate } = await render({ returnUrl: '/account/security' });

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Back' }))).click();

    expect(cancelChallenge).toHaveBeenCalledOnce();
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in'], {
      queryParams: { returnUrl: '/account/security' },
      replaceUrl: true,
    });
  });

  it('switches language through the preference', async () => {
    const { loader } = await render();

    const select = await loader.getHarness(MatSelectHarness);
    await select.clickOptions({ text: 'Español' });

    expect(switchLanguage).toHaveBeenCalledWith('es');
  });
});
