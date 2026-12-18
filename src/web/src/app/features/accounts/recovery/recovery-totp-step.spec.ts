import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
  TestRequest,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { PRODUCT_NAME } from '../../../core/brand/product-name';
import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { Recovery } from './recovery';
import { RecoveryTotpStep } from './recovery-totp-step';

const timing = {
  resendAvailableAt: '2026-12-05T10:01:00Z',
  expiresAt: '2026-12-05T10:15:00Z',
};

const enrollment = {
  qrCode: 'data:image/svg+xml;base64,AAAA',
  manualKey: 'ABCD EFGH',
  issuer: PRODUCT_NAME.display,
  accountLabel: 'ana@example.org',
};

describe('RecoveryTotpStep', () => {
  let controller: HttpTestingController;
  let service: Recovery;
  let step: RecoveryTotpStep;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    service = TestBed.inject(Recovery);
    step = TestBed.inject(RecoveryTotpStep);
  });

  afterEach(() => {
    controller.verify();
  });

  async function request(url: string): Promise<TestRequest> {
    return vi.waitFor(() => controller.expectOne(url));
  }

  async function answer(
    url: string,
    body: object | null,
    init: { status?: number } = {},
  ): Promise<void> {
    const pending = await request(url);

    if (init.status === undefined) {
      pending.flush(body);
      return;
    }

    pending.flush(body, { status: init.status, statusText: 'Failure' });
  }

  async function openSessionStage(totpRequired: boolean): Promise<void> {
    const started = service.start('ana@example.org');
    await answer('/api/antiforgery/token', null);
    await answer('/api/auth/recovery', timing);
    await started;
    const verified = service.verifyProof('123456', 'KEY');
    await answer('/api/auth/recovery/proof', { totpRequired, expiresAt: '2026-12-05T10:30:00Z' });
    await verified;
  }

  it('keeps the new authenticator secret until it is confirmed', async () => {
    await openSessionStage(true);
    const started = step.start();
    await answer('/api/auth/recovery/totp', enrollment);
    expect(await started).toBe('started');
    expect(step.enrollment()).toEqual(enrollment);

    const confirmed = step.confirm('123 456');
    const pending = await request('/api/auth/recovery/totp/confirmation');
    expect(pending.request.body).toEqual({ code: '123456' });
    pending.flush(null);

    expect(await confirmed).toBe('confirmed');
    expect(service.totpConfirmed()).toBe(true);
    expect(step.enrollment()).toBeNull();
  });

  it('reports that the account does not need a new authenticator secret', async () => {
    await openSessionStage(true);

    const outcome = step.start();
    await answer('/api/auth/recovery/totp', { code: 'recovery.totpNotRequired' }, { status: 409 });

    expect(await outcome).toBe('notRequired');
    expect(service.totpRequired()).toBe(false);
  });

  it('counts the attempts left after a wrong authenticator code', async () => {
    await openSessionStage(true);

    const outcome = step.confirm('123456');
    await answer(
      '/api/auth/recovery/totp/confirmation',
      { code: 'totp.codeInvalid', attemptsRemaining: 3 },
      { status: 400 },
    );

    expect(await outcome).toBe('wrong');
    expect(step.attemptsRemaining()).toBe(3);
  });

  it('drops the secret when the authenticator attempts run out', async () => {
    await openSessionStage(true);
    const started = step.start();
    await answer('/api/auth/recovery/totp', enrollment);
    await started;

    const outcome = step.confirm('123456');
    await answer(
      '/api/auth/recovery/totp/confirmation',
      { code: 'totp.codeInvalid', attemptsRemaining: 0 },
      { status: 400 },
    );

    expect(await outcome).toBe('exhausted');
    expect(step.enrollment()).toBeNull();
  });

  it('reports an authenticator code the server finds malformed', async () => {
    await openSessionStage(true);

    const outcome = step.confirm('12');
    await answer(
      '/api/auth/recovery/totp/confirmation',
      { code: 'validation.failed', errors: { code: ['totp.code.format'] } },
      { status: 400 },
    );

    expect(await outcome).toBe('format');
  });

  it('asks for the antiforgery token once for the whole recovery', async () => {
    await openSessionStage(true);

    const outcome = step.start();
    await answer('/api/auth/recovery/totp', enrollment);

    expect(await outcome).toBe('started');
  });

  it('forgets the secret when the recovery ends', async () => {
    await openSessionStage(true);
    const started = step.start();
    await answer('/api/auth/recovery/totp', enrollment);
    await started;

    const cancelled = service.cancel();
    await answer('/api/auth/recovery', null);
    await cancelled;
    TestBed.tick();

    expect(step.enrollment()).toBeNull();
  });

  it('clears the secret on demand', async () => {
    await openSessionStage(true);
    const started = step.start();
    await answer('/api/auth/recovery/totp', enrollment);
    await started;

    step.clear();

    expect(step.enrollment()).toBeNull();
  });

  it('leaves the recovery when the secret is requested after it expired', async () => {
    await openSessionStage(true);

    const outcome = step.start();
    await answer('/api/auth/recovery/totp', { code: 'recovery.invalid' }, { status: 400 });

    expect(await outcome).toBe('invalid');
    expect(service.takeNotice()).toBe('expired');
  });
});
