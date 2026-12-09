import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { problemDetailsInterceptor } from '../../core/http/problem-details-interceptor';
import { PasskeyError } from '../passkeys/passkey-error';
import { Passkeys } from '../passkeys/passkeys';
import { GrantCeremony } from './grant-ceremony';

const begin = { grantId: 'grant-1', passkeyOptions: { challenge: 'challenge' } };

describe('GrantCeremony', () => {
  const passkeys = { get: vi.fn<Passkeys['get']>() };
  let controller: HttpTestingController;
  let ceremony: GrantCeremony;

  beforeEach(() => {
    passkeys.get.mockResolvedValue('{"id":"credential-id"}');
    TestBed.configureTestingModule({
      providers: [
        GrantCeremony,
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        { provide: Passkeys, useValue: passkeys },
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    ceremony = TestBed.inject(GrantCeremony);
  });

  afterEach(() => {
    controller.verify();
    vi.useRealTimers();
  });

  async function answerBegin(): Promise<void> {
    const request = await vi.waitFor(() => controller.expectOne('/api/account/grants'));
    request.flush(begin, { status: 201, statusText: 'Created' });
  }

  async function answerPasskey(body: object, status = 200): Promise<void> {
    const request = await vi.waitFor(() =>
      controller.expectOne('/api/account/grants/grant-1/passkey'),
    );
    request.flush(body, { status, statusText: 'Status' });
  }

  it('begins the grant, asks for the passkey and reports a grant that needs no code', async () => {
    const outcome = ceremony.start('totp.enable');
    const request = await vi.waitFor(() => controller.expectOne('/api/account/grants'));

    expect(request.request.body).toEqual({ action: 'totp.enable', resourceId: null });
    request.flush(begin, { status: 201, statusText: 'Created' });
    await answerPasskey({ totpRequired: false });

    expect(await outcome).toBe('granted');
    expect(passkeys.get).toHaveBeenCalledWith(begin.passkeyOptions);
    expect(ceremony.grantId()).toBe('grant-1');
  });

  it('asks for a code when TOTP is on', async () => {
    const outcome = ceremony.start('totp.disable');
    await answerBegin();
    await answerPasskey({ totpRequired: true });

    expect(await outcome).toBe('codeRequired');
  });

  it('uses the grant prepared while the dialog opened', async () => {
    ceremony.prepare('totp.enable');
    await answerBegin();

    const outcome = ceremony.start('totp.enable');
    await answerPasskey({ totpRequired: false });

    expect(await outcome).toBe('granted');
  });

  it('begins a new grant when the prepared one is too old', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    ceremony.prepare('totp.enable');
    await answerBegin();
    vi.setSystemTime(Date.now() + 5 * 60 * 1000);

    const outcome = ceremony.start('totp.enable');
    await answerBegin();
    await answerPasskey({ totpRequired: false });

    expect(await outcome).toBe('granted');
  });

  it('binds the grant to the target resource', async () => {
    const outcome = ceremony.start('platformAdministrator.grant', 'account-2');
    const request = await vi.waitFor(() => controller.expectOne('/api/account/grants'));

    expect(request.request.body).toEqual({
      action: 'platformAdministrator.grant',
      resourceId: 'account-2',
    });
    request.flush(begin, { status: 201, statusText: 'Created' });
    await answerPasskey({ totpRequired: false });

    expect(await outcome).toBe('granted');
  });

  it('does not reuse a prepared grant of another resource', async () => {
    ceremony.prepare('platformAdministrator.grant', 'account-2');
    await answerBegin();

    const outcome = ceremony.start('platformAdministrator.grant', 'account-3');
    const request = await vi.waitFor(() => controller.expectOne('/api/account/grants'));

    expect(request.request.body).toEqual({
      action: 'platformAdministrator.grant',
      resourceId: 'account-3',
    });
    request.flush(begin, { status: 201, statusText: 'Created' });
    await answerPasskey({ totpRequired: false });

    expect(await outcome).toBe('granted');
  });

  it('prepares a new grant when the person cancels the prompt', async () => {
    passkeys.get.mockRejectedValue(new PasskeyError('cancelled'));
    const outcome = ceremony.start('totp.enable');
    await answerBegin();

    expect(await outcome).toBe('cancelled');
    await answerBegin();
  });

  it('reports an unsupported browser', async () => {
    passkeys.get.mockRejectedValue(new PasskeyError('unsupported'));
    const outcome = ceremony.start('totp.enable');
    await answerBegin();

    expect(await outcome).toBe('unsupported');
  });

  it('reports a failed ceremony', async () => {
    const outcome = ceremony.start('totp.enable');
    await answerBegin();
    await answerPasskey({ code: 'grant.ceremonyFailed' }, 400);

    expect(await outcome).toBe('failed');
  });

  it('reports a precondition that changed with its problem', async () => {
    const outcome = ceremony.start('totp.enable');
    const request = await vi.waitFor(() => controller.expectOne('/api/account/grants'));
    request.flush({ code: 'totp.alreadyEnabled' }, { status: 409, statusText: 'Conflict' });

    expect(await outcome).toBe('error');
    expect(ceremony.problemCode()).toBe('totp.alreadyEnabled');
  });

  describe('code', () => {
    async function reachCodeStep(): Promise<void> {
      const outcome = ceremony.start('totp.disable');
      await answerBegin();
      await answerPasskey({ totpRequired: true });
      await outcome;
    }

    function answerCode(body: object | null, status: number): void {
      controller
        .expectOne('/api/account/grants/grant-1/code')
        .flush(body, { status, statusText: 'Status' });
    }

    it('sends the code without spaces and reports a granted ceremony', async () => {
      await reachCodeStep();

      const outcome = ceremony.submitCode('123 456');
      const request = controller.expectOne('/api/account/grants/grant-1/code');
      request.flush(null, { status: 204, statusText: 'No Content' });

      expect(request.request.body).toEqual({ code: '123456' });
      expect(await outcome).toBe('granted');
    });

    it('keeps the attempts that remain after a wrong code', async () => {
      await reachCodeStep();

      const outcome = ceremony.submitCode('000000');
      answerCode({ code: 'totp.codeInvalid', attemptsRemaining: 2 }, 400);

      expect(await outcome).toBe('wrong');
      expect(ceremony.attemptsRemaining()).toBe(2);
    });

    it('treats the fifth wrong code as an expired grant', async () => {
      await reachCodeStep();

      const outcome = ceremony.submitCode('000000');
      answerCode({ code: 'totp.codeInvalid', attemptsRemaining: 0 }, 400);

      expect(await outcome).toBe('expired');
    });

    it('treats a grant that is no longer valid as expired', async () => {
      await reachCodeStep();

      const outcome = ceremony.submitCode('000000');
      answerCode({ code: 'grant.invalid' }, 403);

      expect(await outcome).toBe('expired');
    });

    it('reports a code with a bad format', async () => {
      await reachCodeStep();

      const outcome = ceremony.submitCode('12');
      answerCode({ code: 'validation.failed', errors: { code: ['totp.code.format'] } }, 400);

      expect(await outcome).toBe('format');
    });

    it('reports any other problem', async () => {
      await reachCodeStep();

      const outcome = ceremony.submitCode('000000');
      answerCode({ code: 'rateLimit.exceeded' }, 429);

      expect(await outcome).toBe('error');
      expect(ceremony.problemCode()).toBe('rateLimit.exceeded');
    });

    it('reports an expired ceremony when there is no grant', async () => {
      expect(await ceremony.submitCode('123456')).toBe('expired');
    });

    it('forgets the grant on reset', async () => {
      await reachCodeStep();

      ceremony.reset();

      expect(ceremony.grantId()).toBeNull();
    });
  });
});
