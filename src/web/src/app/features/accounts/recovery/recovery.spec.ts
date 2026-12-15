import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
  TestRequest,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { Appearance } from '../../../core/appearance/appearance';
import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { PasskeyError } from '../../../shared/passkeys/passkey-error';
import { Passkeys } from '../../../shared/passkeys/passkeys';
import { Recovery } from './recovery';

const timing = {
  resendAvailableAt: '2026-12-05T10:01:00Z',
  expiresAt: '2026-12-05T10:15:00Z',
};

const creationOptions = { challenge: 'challenge', rp: { id: 'localhost' } };

describe('Recovery', () => {
  const passkeys = { create: vi.fn<Passkeys['create']>() };
  let controller: HttpTestingController;
  let service: Recovery;

  beforeEach(() => {
    passkeys.create.mockResolvedValue('{"id":"new-credential"}');
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        { provide: Passkeys, useValue: passkeys },
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    service = TestBed.inject(Recovery);
  });

  afterEach(() => {
    controller.verify();
    vi.useRealTimers();
  });

  async function answerAntiforgery(): Promise<void> {
    (await vi.waitFor(() => controller.expectOne('/api/antiforgery/token'))).flush(null);
  }

  async function request(url: string): Promise<TestRequest> {
    return vi.waitFor(() => controller.expectOne(url));
  }

  async function answer(
    url: string,
    body: object | null,
    init: { status?: number; headers?: Record<string, string> } = {},
  ): Promise<void> {
    const pending = await request(url);

    if (init.status === undefined) {
      pending.flush(body);
      return;
    }

    pending.flush(body, { status: init.status, statusText: 'Failure', headers: init.headers });
  }

  async function openProofStage(): Promise<void> {
    const outcome = service.start('ana@example.org');
    await answerAntiforgery();
    await answer('/api/auth/recovery', timing);
    await outcome;
  }

  async function openSessionStage(totpRequired: boolean): Promise<void> {
    await openProofStage();
    const outcome = service.verifyProof('123456', 'KEY');
    await answer('/api/auth/recovery/proof', {
      totpRequired,
      expiresAt: '2026-12-05T10:30:00Z',
    });
    await outcome;
  }

  it('starts a recovery and moves to the proof stage', async () => {
    const outcome = service.start('ana@example.org');
    await answerAntiforgery();
    const pending = await request('/api/auth/recovery');

    expect(pending.request.body).toEqual({ email: 'ana@example.org' });
    pending.flush(timing);

    expect(await outcome).toBe('sent');
    expect(service.stage()).toBe('proof');
    expect(service.resendAvailableAt()).toEqual(new Date(timing.resendAvailableAt));
    expect(service.expiresAt()).toEqual(new Date(timing.expiresAt));
  });

  it('asks for the antiforgery token only once', async () => {
    await openProofStage();

    const outcome = service.resend();
    await answer('/api/auth/recovery/code', timing);
    await outcome;

    controller.expectNone('/api/antiforgery/token');
  });

  it('reports an e-mail the server finds malformed', async () => {
    const outcome = service.start('nobody');
    await answerAntiforgery();
    await answer(
      '/api/auth/recovery',
      { code: 'validation.failed', errors: { email: ['recovery.email.format'] } },
      { status: 400 },
    );

    expect(await outcome).toBe('format');
    expect(service.stage()).toBeNull();
  });

  it('reports a rate limit with the seconds to wait', async () => {
    const outcome = service.start('ana@example.org');
    await answerAntiforgery();
    await answer(
      '/api/auth/recovery',
      { code: 'rateLimit.exceeded' },
      { status: 429, headers: { 'Retry-After': '90' } },
    );

    expect(await outcome).toBe('rateLimited');
    expect(service.retryAfterSeconds()).toBe(90);
  });

  it('reports an unavailable service', async () => {
    const outcome = service.start('ana@example.org');
    await answerAntiforgery();
    await answer('/api/auth/recovery', { code: 'rateLimit.unavailable' }, { status: 503 });

    expect(await outcome).toBe('unavailable');
    expect(service.problemCode()).toBe('rateLimit.unavailable');
  });

  it('reads the stage from the server when the page reloads', async () => {
    const outcome = service.ensureStage();
    await answer('/api/auth/recovery', {
      stage: 'proof',
      expiresAt: timing.expiresAt,
      resendAvailableAt: timing.resendAvailableAt,
      attemptsRemaining: '4',
      passkeyRegistered: null,
      totpRequired: null,
      totpConfirmed: null,
    });

    expect(await outcome).toBe('proof');
    expect(service.attemptsRemaining()).toBe(4);
    expect(service.resendAvailableAt()).toEqual(new Date(timing.resendAvailableAt));
  });

  it('reads the session progress from the server', async () => {
    const outcome = service.load();
    await answer('/api/auth/recovery', {
      stage: 'session',
      expiresAt: timing.expiresAt,
      resendAvailableAt: null,
      attemptsRemaining: null,
      passkeyRegistered: true,
      totpRequired: true,
      totpConfirmed: false,
    });

    expect(await outcome).toBe('session');
    expect(service.passkeyRegistered()).toBe(true);
    expect(service.totpRequired()).toBe(true);
    expect(service.totpConfirmed()).toBe(false);
  });

  it('does not ask the server again once the stage is known', async () => {
    await openProofStage();

    expect(await service.ensureStage()).toBe('proof');
    controller.expectNone('/api/auth/recovery');
  });

  it('leaves an expired recovery with a notice', async () => {
    const outcome = service.load();
    await answer('/api/auth/recovery', { code: 'recovery.invalid' }, { status: 400 });

    expect(await outcome).toBe('invalid');
    expect(service.takeNotice()).toBe('expired');
    expect(service.takeNotice()).toBeNull();
  });

  it('leaves an unreadable recovery with an unavailable notice', async () => {
    const outcome = service.load();
    await answer('/api/auth/recovery', { code: 'rateLimit.unavailable' }, { status: 503 });

    expect(await outcome).toBe('unavailable');
    expect(service.takeNotice()).toBe('unavailable');
  });

  it('replaces the timing when a new code is requested', async () => {
    await openProofStage();

    const outcome = service.resend();
    await answer('/api/auth/recovery/code', {
      resendAvailableAt: '2026-12-05T10:02:00Z',
      expiresAt: '2026-12-05T10:16:00Z',
    });

    expect(await outcome).toBe('sent');
    expect(service.resendAvailableAt()).toEqual(new Date('2026-12-05T10:02:00Z'));
  });

  it('waits for the seconds the server asks when a new code is requested too early', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-12-05T10:00:10Z'));
    await openProofStage();

    const outcome = service.resend();
    await answer(
      '/api/auth/recovery/code',
      { code: 'recovery.resendTooSoon' },
      { status: 429, headers: { 'Retry-After': '42' } },
    );

    expect(await outcome).toBe('tooSoon');
    const availableAt = service.resendAvailableAt()?.getTime() ?? 0;
    expect(availableAt).toBeGreaterThanOrEqual(new Date('2026-12-05T10:00:52Z').getTime());
    expect(availableAt).toBeLessThan(new Date('2026-12-05T10:00:53Z').getTime());
  });

  it('leaves the recovery when a new code is requested after it expired', async () => {
    await openProofStage();

    const outcome = service.resend();
    await answer('/api/auth/recovery/code', { code: 'recovery.invalid' }, { status: 400 });

    expect(await outcome).toBe('invalid');
    expect(service.stage()).toBeNull();
    expect(service.takeNotice()).toBe('expired');
  });

  it('opens the session stage when the proof is accepted', async () => {
    await openProofStage();

    const outcome = service.verifyProof('123456', 'ABCD');
    const pending = await request('/api/auth/recovery/proof');

    expect(pending.request.body).toEqual({ code: '123456', recoveryKey: 'ABCD' });
    pending.flush({ totpRequired: true, expiresAt: '2026-12-05T10:30:00Z' });

    expect(await outcome).toBe('accepted');
    expect(service.stage()).toBe('session');
    expect(service.totpRequired()).toBe(true);
    expect(service.passkeyRegistered()).toBe(false);
  });

  it('counts the attempts left after a wrong proof', async () => {
    await openProofStage();

    const outcome = service.verifyProof('123456', 'ABCD');
    await answer(
      '/api/auth/recovery/proof',
      { code: 'recovery.proofInvalid', attemptsRemaining: 4 },
      { status: 400 },
    );

    expect(await outcome).toBe('wrong');
    expect(service.attemptsRemaining()).toBe(4);
    expect(service.stage()).toBe('proof');
  });

  it('forgets the recovery and leaves a notice when the attempts run out', async () => {
    await openProofStage();

    const outcome = service.verifyProof('123456', 'ABCD');
    await answer(
      '/api/auth/recovery/proof',
      { code: 'recovery.attemptsExhausted' },
      { status: 400 },
    );

    expect(await outcome).toBe('exhausted');
    expect(service.stage()).toBeNull();
    expect(service.takeNotice()).toBe('attemptsExhausted');
  });

  it('leaves the recovery when the proof arrives after it expired', async () => {
    await openProofStage();

    const outcome = service.verifyProof('123456', 'ABCD');
    await answer('/api/auth/recovery/proof', { code: 'recovery.invalid' }, { status: 400 });

    expect(await outcome).toBe('invalid');
    expect(service.takeNotice()).toBe('expired');
  });

  it('reports which proof field the server found malformed', async () => {
    await openProofStage();

    const codeOutcome = service.verifyProof('1', 'ABCD');
    await answer(
      '/api/auth/recovery/proof',
      { code: 'validation.failed', errors: { code: ['recovery.code.format'] } },
      { status: 400 },
    );
    expect(await codeOutcome).toBe('codeFormat');

    const keyOutcome = service.verifyProof('123456', 'A');
    await answer(
      '/api/auth/recovery/proof',
      { code: 'validation.failed', errors: { recoveryKey: ['recovery.key.format'] } },
      { status: 400 },
    );
    expect(await keyOutcome).toBe('keyFormat');
  });

  it('cancels the recovery and forgets it', async () => {
    await openProofStage();

    const outcome = service.cancel();
    const pending = await request('/api/auth/recovery');
    expect(pending.request.method).toBe('DELETE');
    pending.flush(null);
    await outcome;

    expect(service.stage()).toBeNull();
  });

  it('forgets the recovery even when cancelling fails', async () => {
    await openProofStage();

    const outcome = service.cancel();
    await answer('/api/auth/recovery', { code: 'rateLimit.unavailable' }, { status: 503 });
    await outcome;

    expect(service.stage()).toBeNull();
  });

  it('creates a passkey and sends it to the server', async () => {
    await openSessionStage(false);

    const outcome = service.createPasskey();
    await answer('/api/auth/recovery/passkey-creation-options', creationOptions);
    const pending = await request('/api/auth/recovery/passkey');

    expect(passkeys.create).toHaveBeenCalledWith(creationOptions);
    expect(pending.request.body).toEqual({ credential: '{"id":"new-credential"}' });
    pending.flush(null);

    expect(await outcome).toBe('created');
    expect(service.passkeyRegistered()).toBe(true);
  });

  it('uses the options prepared while the page was opening', async () => {
    await openSessionStage(false);
    service.preparePasskey();
    await answer('/api/auth/recovery/passkey-creation-options', creationOptions);

    const outcome = service.createPasskey();
    (await request('/api/auth/recovery/passkey')).flush(null);

    expect(await outcome).toBe('created');
  });

  it('prepares new options after the person cancels the ceremony', async () => {
    await openSessionStage(false);
    passkeys.create.mockRejectedValue(new PasskeyError('cancelled'));

    const outcome = service.createPasskey();
    await answer('/api/auth/recovery/passkey-creation-options', creationOptions);

    expect(await outcome).toBe('cancelled');
    controller.expectNone('/api/auth/recovery/passkey');
    await answer('/api/auth/recovery/passkey-creation-options', creationOptions);
  });

  it('reports an unsupported browser without preparing new options', async () => {
    await openSessionStage(false);
    passkeys.create.mockRejectedValue(new PasskeyError('unsupported'));

    const outcome = service.createPasskey();
    await answer('/api/auth/recovery/passkey-creation-options', creationOptions);

    expect(await outcome).toBe('unsupported');
    controller.expectNone('/api/auth/recovery/passkey-creation-options');
  });

  it('maps recovery.passkeyFailed to a failure and prepares new options', async () => {
    await openSessionStage(false);

    const outcome = service.createPasskey();
    await answer('/api/auth/recovery/passkey-creation-options', creationOptions);
    await answer('/api/auth/recovery/passkey', { code: 'recovery.passkeyFailed' }, { status: 400 });

    expect(await outcome).toBe('failed');
    await answer('/api/auth/recovery/passkey-creation-options', creationOptions);
  });

  it('leaves the recovery when the passkey arrives after it expired', async () => {
    await openSessionStage(false);

    const outcome = service.createPasskey();
    await answer(
      '/api/auth/recovery/passkey-creation-options',
      { code: 'recovery.invalid' },
      { status: 400 },
    );

    expect(await outcome).toBe('invalid');
    expect(service.takeNotice()).toBe('expired');
  });

  it('completes the recovery and keeps the new key in memory only', async () => {
    await openSessionStage(false);

    const outcome = service.complete();
    await answer('/api/auth/recovery/completion', {
      recoveryKey: 'ABCD-EFGH',
      language: 'es',
      appearance: 'Dark',
    });

    expect(await outcome).toBe('completed');
    expect(TestBed.inject(Appearance).choice()).toBe('Dark');
    expect(service.recoveryKey()).toBe('ABCD-EFGH');
    expect(service.stage()).toBeNull();
  });

  it('remembers whether the completed recovery had a TOTP step, until the key is cleared', async () => {
    await openSessionStage(true);

    const outcome = service.complete();
    await answer('/api/auth/recovery/completion', { recoveryKey: 'ABCD-EFGH' });
    await outcome;

    expect(service.completedWithTotp()).toBe(true);
    service.clearRecoveryKey();
    expect(service.completedWithTotp()).toBe(false);
  });

  it('reports a recovery that still misses a piece', async () => {
    await openSessionStage(false);

    const outcome = service.complete();
    await answer('/api/auth/recovery/completion', { code: 'recovery.incomplete' }, { status: 409 });

    expect(await outcome).toBe('incomplete');
    expect(service.stage()).toBe('session');
  });

  it('leaves the recovery when completing it after it expired', async () => {
    await openSessionStage(false);

    const outcome = service.complete();
    await answer('/api/auth/recovery/completion', { code: 'recovery.invalid' }, { status: 400 });

    expect(await outcome).toBe('invalid');
    expect(service.takeNotice()).toBe('expired');
  });

  it('keeps the key in memory when its saving is acknowledged, so the page can leave first', async () => {
    await openSessionStage(false);
    const completed = service.complete();
    await answer('/api/auth/recovery/completion', { recoveryKey: 'ABCD-EFGH' });
    await completed;

    const outcome = service.acknowledgeRecoveryKey();
    await answer('/api/account/recovery-key/acknowledgment', null);

    expect(await outcome).toBe(true);
    expect(service.recoveryKey()).toBe('ABCD-EFGH');
  });

  it('keeps the key when acknowledging fails', async () => {
    await openSessionStage(false);
    const completed = service.complete();
    await answer('/api/auth/recovery/completion', { recoveryKey: 'ABCD-EFGH' });
    await completed;

    const outcome = service.acknowledgeRecoveryKey();
    await answer(
      '/api/account/recovery-key/acknowledgment',
      { code: 'rateLimit.unavailable' },
      { status: 503 },
    );

    expect(await outcome).toBe(false);
    expect(service.recoveryKey()).toBe('ABCD-EFGH');
    expect(service.problemCode()).toBe('rateLimit.unavailable');
  });

  it('clears the key on demand', async () => {
    await openSessionStage(true);
    const completed = service.complete();
    await answer('/api/auth/recovery/completion', { recoveryKey: 'ABCD-EFGH' });
    await completed;

    service.clearRecoveryKey();

    expect(service.recoveryKey()).toBeNull();
  });

  it('opens the key step after finishing the recovery', async () => {
    await openSessionStage(false);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    const outcome = service.finish();
    await answer('/api/auth/recovery/completion', { recoveryKey: 'ABCD-EFGH' });

    expect(await outcome).toBeNull();
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery', 'session', 'key']);
  });

  it('returns to the e-mail step when finishing a recovery that expired', async () => {
    await openSessionStage(false);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    const outcome = service.finish();
    await answer('/api/auth/recovery/completion', { code: 'recovery.invalid' }, { status: 400 });

    expect(await outcome).toBeNull();
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery']);
  });

  it('hands back a failure while finishing and stays on the page', async () => {
    await openSessionStage(false);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    const outcome = service.finish();
    await answer('/api/auth/recovery/completion', { code: 'recovery.incomplete' }, { status: 409 });

    expect(await outcome).toBe('incomplete');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('cancels the recovery and opens the sign-in page', async () => {
    await openSessionStage(false);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    const outcome = service.cancelToSignIn();
    await answer('/api/auth/recovery', null);
    await outcome;

    expect(service.stage()).toBeNull();
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in']);
  });
});
