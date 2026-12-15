import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
  TestRequest,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { Appearance } from '../../../core/appearance/appearance';
import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { SignedInPreferences } from '../../../core/account-preferences/signed-in-preferences';
import { PasskeyError } from '../../../shared/passkeys/passkey-error';
import { Passkeys } from '../../../shared/passkeys/passkeys';
import { SignIn } from './sign-in';

const requestOptions = { challenge: 'challenge', rpId: 'localhost' };

describe('SignIn', () => {
  const passkeys = { get: vi.fn<Passkeys['get']>() };
  let controller: HttpTestingController;
  let service: SignIn;

  beforeEach(() => {
    passkeys.get.mockResolvedValue('{"id":"credential-id"}');
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        { provide: Passkeys, useValue: passkeys },
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    service = TestBed.inject(SignIn);
  });

  afterEach(() => {
    controller.verify();
    vi.useRealTimers();
  });

  async function answerOptions(): Promise<void> {
    const antiforgery = await vi.waitFor(() => controller.expectOne('/api/antiforgery/token'));
    antiforgery.flush(null);
    const options = await vi.waitFor(() =>
      controller.expectOne('/api/auth/sign-in/passkey-options'),
    );
    options.flush(requestOptions);
  }

  async function signInRequest(): Promise<TestRequest> {
    return vi.waitFor(() => controller.expectOne('/api/auth/sign-in'));
  }

  it('requests the options, asks the browser for an assertion and sends it', async () => {
    const outcome = service.signInWithPasskey();
    await answerOptions();
    const request = await signInRequest();

    expect(request.request.body).toEqual({ credential: '{"id":"credential-id"}' });
    expect(passkeys.get).toHaveBeenCalledWith(requestOptions);
    request.flush({ totpRequired: false });

    expect(await outcome).toBe('signedIn');
  });

  it('applies the appearance and remembers the language of the account after signing in', async () => {
    const remember = vi.spyOn(TestBed.inject(SignedInPreferences), 'remember');
    const outcome = service.signInWithPasskey();
    await answerOptions();
    (await signInRequest()).flush({ totpRequired: false, language: 'es', appearance: 'Dark' });

    expect(await outcome).toBe('signedIn');
    expect(remember).toHaveBeenCalledExactlyOnceWith({
      totpRequired: false,
      language: 'es',
      appearance: 'Dark',
    });
    expect(TestBed.inject(Appearance).choice()).toBe('Dark');
  });

  it('keeps the preferences back until the code is verified', async () => {
    const remember = vi.spyOn(TestBed.inject(SignedInPreferences), 'remember');
    const outcome = service.signInWithPasskey();
    await answerOptions();
    (await signInRequest()).flush({ totpRequired: true, language: null, appearance: null });

    expect(await outcome).toBe('totpRequired');
    expect(remember).not.toHaveBeenCalled();
  });

  it('reports that a TOTP code is required', async () => {
    const outcome = service.signInWithPasskey();
    await answerOptions();
    (await signInRequest()).flush({ totpRequired: true });

    expect(await outcome).toBe('totpRequired');
  });

  it('uses the options prepared while the page was opening', async () => {
    service.prepare();
    await answerOptions();

    const outcome = service.signInWithPasskey();
    const request = await signInRequest();
    request.flush({ totpRequired: false });

    expect(await outcome).toBe('signedIn');
    expect(passkeys.get).toHaveBeenCalledWith(requestOptions);
  });

  it('asks again for options that are too old', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    service.prepare();
    await answerOptions();
    vi.setSystemTime(Date.now() + 5 * 60 * 1000);

    const outcome = service.signInWithPasskey();
    await answerOptions();
    (await signInRequest()).flush({ totpRequired: false });

    expect(await outcome).toBe('signedIn');
  });

  it('sends nothing when the ceremony is cancelled and prepares new options', async () => {
    passkeys.get.mockRejectedValue(new PasskeyError('cancelled'));
    const outcome = service.signInWithPasskey();
    await answerOptions();

    expect(await outcome).toBe('cancelled');
    controller.expectNone('/api/auth/sign-in');
    await answerOptions();
  });

  it('reports an unsupported browser without preparing new options', async () => {
    passkeys.get.mockRejectedValue(new PasskeyError('unsupported'));
    const outcome = service.signInWithPasskey();
    await answerOptions();

    expect(await outcome).toBe('unsupported');
    controller.expectNone('/api/auth/sign-in/passkey-options');
  });

  it('maps signIn.failed to a failure with no detail', async () => {
    const outcome = service.signInWithPasskey();
    await answerOptions();
    (await signInRequest()).flush(
      { code: 'signIn.failed' },
      { status: 400, statusText: 'Bad Request' },
    );

    expect(await outcome).toBe('failed');
    expect(service.problemCode()).toBe('signIn.failed');
    await answerOptions();
  });

  it('keeps the Retry-After seconds of a rate limit and does not ask for new options', async () => {
    const outcome = service.signInWithPasskey();
    await answerOptions();
    (await signInRequest()).flush(
      { code: 'rateLimit.exceeded' },
      { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '299' } },
    );

    expect(await outcome).toBe('rateLimited');
    expect(service.retryAfterSeconds()).toBe(299);
    controller.expectNone('/api/auth/sign-in/passkey-options');
  });

  it('reports a rate limit of the options request', async () => {
    const outcome = service.signInWithPasskey();
    const antiforgery = await vi.waitFor(() => controller.expectOne('/api/antiforgery/token'));
    antiforgery.flush(null);
    const options = await vi.waitFor(() =>
      controller.expectOne('/api/auth/sign-in/passkey-options'),
    );
    options.flush(
      { code: 'rateLimit.exceeded' },
      { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '60' } },
    );

    expect(await outcome).toBe('rateLimited');
    expect(service.retryAfterSeconds()).toBe(60);
  });

  it('reports an unavailable service', async () => {
    const outcome = service.signInWithPasskey();
    await answerOptions();
    (await signInRequest()).flush(
      { code: 'rateLimit.unavailable' },
      { status: 503, statusText: 'Service Unavailable' },
    );

    expect(await outcome).toBe('unavailable');
  });

  it('reports any other problem with its code', async () => {
    const outcome = service.signInWithPasskey();
    await answerOptions();
    (await signInRequest()).flush(
      { code: 'antiforgery.invalid' },
      { status: 400, statusText: 'Bad Request' },
    );

    expect(await outcome).toBe('error');
    expect(service.problemCode()).toBe('antiforgery.invalid');
  });

  it('reports an unexpected error as generic', async () => {
    passkeys.get.mockRejectedValue(new Error('boom'));
    const outcome = service.signInWithPasskey();
    await answerOptions();

    expect(await outcome).toBe('error');
    expect(service.problemCode()).toBe('problem.generic');
  });

  describe('challenge', () => {
    it('restores the attempts that remain', async () => {
      const outcome = service.loadChallenge();
      controller
        .expectOne('/api/auth/sign-in/challenge')
        .flush({ attemptsRemaining: 4, expiresAt: '2026-12-02T10:05:00Z' });

      expect(await outcome).toBe('ready');
      expect(service.attemptsRemaining()).toBe(4);
    });

    it('reads attempts that the contract types as a string', async () => {
      const outcome = service.loadChallenge();
      controller
        .expectOne('/api/auth/sign-in/challenge')
        .flush({ attemptsRemaining: '5', expiresAt: '2026-12-02T10:05:00Z' });
      await outcome;

      expect(service.attemptsRemaining()).toBe(5);
    });

    it('leaves a notice when the sign-in step is no longer valid', async () => {
      const outcome = service.loadChallenge();
      controller
        .expectOne('/api/auth/sign-in/challenge')
        .flush({ code: 'signIn.challengeInvalid' }, { status: 400, statusText: 'Bad Request' });

      expect(await outcome).toBe('invalid');
      expect(service.takeNotice()).toBe('challengeInvalid');
      expect(service.takeNotice()).toBeNull();
    });

    it('reports a rate limit with its wait', async () => {
      const outcome = service.loadChallenge();
      controller
        .expectOne('/api/auth/sign-in/challenge')
        .flush(
          { code: 'rateLimit.exceeded' },
          { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '90' } },
        );

      expect(await outcome).toBe('rateLimited');
      expect(service.retryAfterSeconds()).toBe(90);
    });

    it('reports an unavailable service', async () => {
      const outcome = service.loadChallenge();
      controller
        .expectOne('/api/auth/sign-in/challenge')
        .flush({ code: 'rateLimit.unavailable' }, { status: 503, statusText: 'Unavailable' });

      expect(await outcome).toBe('unavailable');
      expect(service.problemCode()).toBe('rateLimit.unavailable');
    });

    it('cancels the challenge', async () => {
      const cancelling = service.cancelChallenge();
      const request = controller.expectOne('/api/auth/sign-in/challenge');
      request.flush(null, { status: 204, statusText: 'No Content' });
      await cancelling;

      expect(request.request.method).toBe('DELETE');
    });

    it('does not fail when cancelling fails', async () => {
      const cancelling = service.cancelChallenge();
      controller
        .expectOne('/api/auth/sign-in/challenge')
        .flush({ code: 'problem.generic' }, { status: 500, statusText: 'Error' });

      await expect(cancelling).resolves.toBeUndefined();
    });
  });

  describe('verifyCode', () => {
    function answer(
      body: object | null,
      status: number,
      headers: Record<string, string> = {},
    ): void {
      controller
        .expectOne('/api/auth/sign-in/challenge/code')
        .flush(body, { status, statusText: 'Status', headers });
    }

    it('sends the code and reports the session', async () => {
      const outcome = service.verifyCode('123456');
      const request = controller.expectOne('/api/auth/sign-in/challenge/code');
      request.flush({ language: 'pt-BR', appearance: 'Light' });

      expect(request.request.body).toEqual({ code: '123456' });
      expect(await outcome).toBe('signedIn');
      expect(TestBed.inject(Appearance).choice()).toBe('Light');
    });

    it('keeps the attempts the server reports after a wrong code', async () => {
      const outcome = service.verifyCode('123456');
      answer({ code: 'totp.codeInvalid', attemptsRemaining: 3 }, 400);

      expect(await outcome).toBe('wrong');
      expect(service.attemptsRemaining()).toBe(3);
      expect(service.takeNotice()).toBeNull();
    });

    it('leaves a notice when the fifth wrong code discards the sign-in', async () => {
      const outcome = service.verifyCode('123456');
      answer({ code: 'totp.codeInvalid', attemptsRemaining: 0 }, 400);

      expect(await outcome).toBe('exhausted');
      expect(service.takeNotice()).toBe('attemptsExhausted');
    });

    it('reports a code with a bad format without counting it', async () => {
      const outcome = service.verifyCode('12');
      answer({ code: 'validation.failed', errors: { code: ['totp.code.format'] } }, 400);

      expect(await outcome).toBe('format');
    });

    it('leaves a notice when the sign-in step expired', async () => {
      const outcome = service.verifyCode('123456');
      answer({ code: 'signIn.challengeInvalid' }, 400);

      expect(await outcome).toBe('invalid');
      expect(service.takeNotice()).toBe('challengeInvalid');
    });

    it('reports a rate limit with its wait', async () => {
      const outcome = service.verifyCode('123456');
      answer({ code: 'rateLimit.exceeded' }, 429, { 'Retry-After': '120' });

      expect(await outcome).toBe('rateLimited');
      expect(service.retryAfterSeconds()).toBe(120);
    });

    it('reports an unavailable service', async () => {
      const outcome = service.verifyCode('123456');
      answer({ code: 'rateLimit.unavailable' }, 503);

      expect(await outcome).toBe('unavailable');
    });

    it('reports any other problem with its code', async () => {
      const outcome = service.verifyCode('123456');
      answer({ code: 'antiforgery.invalid' }, 400);

      expect(await outcome).toBe('error');
      expect(service.problemCode()).toBe('antiforgery.invalid');
    });
  });
});
