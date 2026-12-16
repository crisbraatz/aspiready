import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { afterEach, describe, expect, it, type MockInstance, vi } from 'vitest';

import { SignedInPreferences } from '../../../../core/account-preferences/signed-in-preferences';
import { ProblemCode } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { SignedInDestination } from '../../../../core/navigation/signed-in-destination';
import { SignIn, SignInNotice, SignInOutcome } from '../sign-in';
import { SignInPage } from './sign-in-page';

const destination = '/organizations/0193-a';

describe('SignInPage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();
  const save = vi.fn<(code: string) => void>();
  const openInLanguage = vi.fn<(code: string, url: string) => void>();
  const prepare = vi.fn<() => void>();
  const signInWithPasskey = vi.fn<() => Promise<SignInOutcome>>();

  afterEach(() => {
    vi.useRealTimers();
  });

  async function render(
    options: {
      returnUrl?: string;
      notice?: SignInNotice;
      queryNotice?: string;
      problemCode?: ProblemCode;
      retryAfterSeconds?: number | null;
      mode?: string;
      fakeTimers?: boolean;
    } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    fixture: ComponentFixture<SignInPage>;
    navigate: MockInstance<Router['navigate']>;
    navigateByUrl: MockInstance<Router['navigateByUrl']>;
  }> {
    const queryParamMap = convertToParamMap({
      ...(options.returnUrl === undefined ? {} : { returnUrl: options.returnUrl }),
      ...(options.queryNotice === undefined ? {} : { notice: options.queryNotice }),
    });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap } } },
        {
          provide: SignIn,
          useValue: {
            prepare,
            takeNotice: () => options.notice ?? null,
            signInWithPasskey,
            retryAfterSeconds: signal(options.retryAfterSeconds ?? null),
            problemCode: signal(options.problemCode ?? 'problem.generic'),
          },
        },
        { provide: LocalizationSettings, useValue: { mode: signal(options.mode ?? 'multi') } },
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
    const fixture = TestBed.createComponent(SignInPage);
    await (options.fakeTimers === true ? vi.advanceTimersByTimeAsync(20) : fixture.whenStable());

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      fixture,
      navigate,
      navigateByUrl,
    };
  }

  async function pressSignIn(loader: HarnessLoader): Promise<void> {
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Sign in with passkey' }));
    await button.click();
  }

  it('asks for the passkey and prepares the options while the page opens', async () => {
    const { element } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Sign in');
    expect(element.textContent).toContain('Use the passkey on this device or a security key.');
    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(prepare).toHaveBeenCalled();
  });

  it('offers the Lost access link to the recovery, after the passkey button', async () => {
    const { element } = await render();

    const link = element.querySelector<HTMLAnchorElement>('a[href="/recovery"]');
    const button = element.querySelector('button');

    expect(link?.textContent.trim()).toBe('Lost access?');
    expect(link?.getAttribute('role')).toBeNull();
    expect(button?.compareDocumentPosition(link as Node)).toBe(Node.DOCUMENT_POSITION_FOLLOWING);
  });

  it('reaches the Lost access link by keyboard', async () => {
    const { loader } = await render();

    const link = await loader.getHarness(MatButtonHarness.with({ text: 'Lost access?' }));

    expect(await link.isDisabled()).toBe(false);
    expect(await (await link.host()).getAttribute('tabindex')).not.toBe('-1');
  });

  it('goes to the signed-in destination after signing in without a return URL', async () => {
    signInWithPasskey.mockResolvedValue('signedIn');
    const { loader, navigateByUrl } = await render();

    await pressSignIn(loader);

    expect(navigateByUrl).toHaveBeenCalledExactlyOnceWith(destination);
  });

  it('loads the return URL in the account language when it differs from the running one', async () => {
    signInWithPasskey.mockResolvedValue('signedIn');
    const { loader, navigateByUrl } = await render({ returnUrl: '/account/security?tab=1' });
    TestBed.inject(SignedInPreferences).remember({ language: 'es', appearance: 'Dark' });

    await pressSignIn(loader);

    expect(openInLanguage).toHaveBeenCalledExactlyOnceWith('es', '/account/security?tab=1');
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  it('goes back to the local return URL after signing in', async () => {
    signInWithPasskey.mockResolvedValue('signedIn');
    const { loader, navigateByUrl } = await render({ returnUrl: '/account/security?tab=1' });

    await pressSignIn(loader);

    expect(navigateByUrl).toHaveBeenCalledExactlyOnceWith('/account/security?tab=1');
  });

  it.each(['https://evil.test', '//evil.test', '/\\evil.test'])(
    'ignores the return URL %s',
    async (returnUrl) => {
      signInWithPasskey.mockResolvedValue('signedIn');
      const { loader, navigateByUrl } = await render({ returnUrl });

      await pressSignIn(loader);

      expect(navigateByUrl).toHaveBeenCalledExactlyOnceWith(destination);
    },
  );

  it('opens the code step and keeps the return URL when TOTP is required', async () => {
    signInWithPasskey.mockResolvedValue('totpRequired');
    const { loader, navigate } = await render({ returnUrl: '/account/security' });

    await pressSignIn(loader);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in/code'], {
      queryParams: { returnUrl: '/account/security' },
    });
  });

  it('opens the code step without a query when there is no return URL', async () => {
    signInWithPasskey.mockResolvedValue('totpRequired');
    const { loader, navigate } = await render();

    await pressSignIn(loader);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in/code'], { queryParams: {} });
  });

  it('shows a retry message when the ceremony is cancelled and lets the person try again', async () => {
    signInWithPasskey.mockResolvedValue('cancelled');
    const { loader, element, navigate, navigateByUrl } = await render();

    await pressSignIn(loader);

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Sign-in was cancelled. Nothing was changed. Try again when ready.',
    );
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Sign in with passkey' }));
    expect(await button.isDisabled()).toBe(false);
    expect(navigate).not.toHaveBeenCalled();
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  it.each([
    ['failed', "We couldn't sign you in with that passkey. Try again."],
    ['unsupported', "This browser can't use passkeys. Use a current browser or device."],
  ] as const)('shows the %s message', async (outcome, message) => {
    signInWithPasskey.mockResolvedValue(outcome);
    const { loader, element } = await render();

    await pressSignIn(loader);

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(message);
  });

  it('shows the same generic message for every server-side sign-in failure', async () => {
    signInWithPasskey.mockResolvedValue('failed');
    const { loader, element } = await render({ problemCode: 'signIn.failed' });

    await pressSignIn(loader);

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      "We couldn't sign you in with that passkey. Try again.",
    );
  });

  it('shows the service message when the service is unavailable', async () => {
    signInWithPasskey.mockResolvedValue('unavailable');
    const { loader, element } = await render({ problemCode: 'rateLimit.unavailable' });

    await pressSignIn(loader);

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'The service is unavailable right now. Try again soon.',
    );
  });

  it('shows the problem message of any other failure', async () => {
    signInWithPasskey.mockResolvedValue('error');
    const { loader, element } = await render({ problemCode: 'antiforgery.invalid' });

    await pressSignIn(loader);

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Your session check failed. Reload the page and try again.',
    );
  });

  it('counts down when rate limited, disables the button and enables it when the wait ends', async () => {
    vi.useFakeTimers();
    signInWithPasskey.mockResolvedValue('rateLimited');
    const { element } = await render({ retryAfterSeconds: 3, fakeTimers: true });
    const button = element.querySelector('button');

    button?.click();
    await vi.advanceTimersByTimeAsync(20);

    expect(element.querySelector('app-rate-limit-notice time')?.textContent).toBe('0:03');
    expect(button?.getAttribute('aria-disabled')).toBe('true');

    await vi.advanceTimersByTimeAsync(3000);
    await vi.advanceTimersByTimeAsync(20);

    expect(element.querySelector('app-rate-limit-notice')).toBeNull();
    expect(button?.getAttribute('aria-disabled')).not.toBe('true');
  });

  it('shows the notice left by the code step', async () => {
    const { element } = await render({ notice: 'attemptsExhausted' });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Too many wrong codes. Sign in with your passkey again.',
    );
  });

  it('shows the notice for an expired sign-in step', async () => {
    const { element } = await render({ notice: 'challengeInvalid' });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'This sign-in step has expired. Sign in with your passkey again.',
    );
  });

  it('tells a person whose account was just deleted, in a status region', async () => {
    const { element } = await render({ queryNotice: 'accountDeleted' });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Your account was deleted. Everything linked to it was erased.',
    );
  });

  it('ignores any other notice value in the URL', async () => {
    const { element } = await render({ queryNotice: '<b>hello</b>' });

    expect(element.querySelector('section [role="status"]')).toBeNull();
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
