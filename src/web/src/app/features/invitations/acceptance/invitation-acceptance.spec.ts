import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
  TestRequest,
} from '@angular/common/http/testing';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { PasskeyError } from '../../../shared/passkeys/passkey-error';
import { Passkeys } from '../../../shared/passkeys/passkeys';
import { InvitationAcceptance } from './invitation-acceptance';

const summary = { email: 'ana@example.com', expiresAt: '2026-12-02T10:00:00Z' };
const creationOptions = { challenge: 'challenge' };
const recoveryKey = 'AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH';
const organizationId = '0193a1f0-0000-7000-8000-000000000001';

describe('InvitationAcceptance', () => {
  const passkeys = { create: vi.fn<Passkeys['create']>() };
  let controller: HttpTestingController;
  let service: InvitationAcceptance;

  beforeEach(() => {
    window.sessionStorage.clear();
    window.history.replaceState(null, '', '/en/invitation');
    passkeys.create.mockResolvedValue('{"id":"credential-id"}');
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        { provide: Passkeys, useValue: passkeys },
        { provide: LOCALE_ID, useValue: 'pt-BR' },
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    service = TestBed.inject(InvitationAcceptance);
  });

  afterEach(() => {
    controller.verify();
  });

  function requestTo(url: string): Promise<TestRequest> {
    return vi.waitFor(() => controller.expectOne(url));
  }

  it('removes the fragment before any request is sent and exchanges the token', async () => {
    window.history.replaceState(null, '', '/en/invitation#token=abc123');

    const opened = service.open();

    expect(window.location.hash).toBe('');
    expect(window.location.pathname).toBe('/en/invitation');
    (await requestTo('/api/antiforgery/token')).flush(null);
    const exchange = await requestTo('/api/invitations/exchange');
    expect(exchange.request.method).toBe('POST');
    expect(exchange.request.body).toEqual({ token: 'abc123' });
    exchange.flush(summary);

    expect(await opened).toBe(true);
    expect(service.state()).toBe('ready');
    expect(service.summary()).toEqual(summary);
  });

  it('asks the server for the current invitation when there is no fragment', async () => {
    const opened = service.open();

    (await requestTo('/api/invitations/current')).flush(summary);

    expect(await opened).toBe(true);
    expect(service.summary()).toEqual(summary);
  });

  it.each([
    ['invitation.invalid', 400, {}, 'invalid'],
    ['invitation.expired', 410, {}, 'expired'],
    ['rateLimit.exceeded', 429, { 'Retry-After': '120' }, 'rateLimited'],
    ['rateLimit.unavailable', 503, {}, 'unavailable'],
    ['antiforgery.invalid', 400, {}, 'error'],
  ])('maps %s (%i) to the %s state', async (code, status, headers, expected) => {
    const opened = service.open();

    (await requestTo('/api/invitations/current')).flush(
      { code },
      { status, statusText: code, headers },
    );

    expect(await opened).toBe(false);
    expect(service.state()).toBe(expected);
  });

  it('keeps the retry delay of a rate limited response', async () => {
    const opened = service.open();

    (await requestTo('/api/invitations/current')).flush(
      { code: 'rateLimit.exceeded' },
      { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '120' } },
    );
    await opened;

    expect(service.retryAfterSeconds()).toBe(120);
  });

  it('exchanges the same token again after a transient failure', async () => {
    window.history.replaceState(null, '', '/en/invitation#token=abc123');
    const first = service.open();
    (await requestTo('/api/antiforgery/token')).flush(null);
    (await requestTo('/api/invitations/exchange')).flush(null, {
      status: 500,
      statusText: 'Error',
    });
    await first;

    const second = service.open();
    (await requestTo('/api/invitations/exchange')).flush(summary);

    expect(await second).toBe(true);
  });

  it('forgets the token once the server says it is invalid', async () => {
    window.history.replaceState(null, '', '/en/invitation#token=abc123');
    const first = service.open();
    (await requestTo('/api/antiforgery/token')).flush(null);
    (await requestTo('/api/invitations/exchange')).flush(
      { code: 'invitation.invalid' },
      { status: 400, statusText: 'Bad Request' },
    );
    await first;

    const second = service.open();

    (await requestTo('/api/invitations/current')).flush(summary);
    expect(await second).toBe(true);
  });

  it('keeps the typed name in the session storage', () => {
    service.setName('Ana');

    expect(window.sessionStorage.getItem('aspiready.invitation.name')).toBe('Ana');
    expect(service.name()).toBe('Ana');
  });

  describe('createPasskey', () => {
    async function openInvitation(): Promise<void> {
      const opened = service.ensureSummary();
      (await requestTo('/api/invitations/current')).flush(summary);
      await opened;
      service.setName('Ana');
    }

    async function answerOptions(): Promise<void> {
      (await requestTo('/api/antiforgery/token')).flush(null);
      const options = await requestTo('/api/invitations/current/passkey-creation-options');
      expect(options.request.body).toEqual({ name: 'Ana' });
      options.flush(creationOptions);
    }

    it('creates the account and keeps the recovery key in memory only', async () => {
      await openInvitation();

      const created = service.createPasskey();
      await answerOptions();
      const acceptance = await requestTo('/api/invitations/current/acceptance');
      expect(acceptance.request.body).toEqual({
        name: 'Ana',
        credential: '{"id":"credential-id"}',
        language: 'pt-BR',
      });
      acceptance.flush({ recoveryKey, organizationId }, { status: 201, statusText: 'Created' });

      expect(await created).toBe('created');
      expect(passkeys.create).toHaveBeenCalledWith(creationOptions);
      expect(service.recoveryKey()).toBe(recoveryKey);
      expect(service.organizationId()).toBe(organizationId);
      expect(service.name()).toBe('');
      expect(window.sessionStorage.getItem('aspiready.invitation.name')).toBeNull();
    });

    it('uses prefetched options so the browser call runs directly in the click', async () => {
      await openInvitation();
      const prepared = service.preparePasskey();
      await answerOptions();
      await prepared;

      const created = service.createPasskey();

      expect(passkeys.create).toHaveBeenCalledExactlyOnceWith(creationOptions);
      controller.expectNone('/api/invitations/current/passkey-creation-options');
      (await requestTo('/api/invitations/current/acceptance')).flush(
        { recoveryKey, organizationId },
        { status: 201, statusText: 'Created' },
      );
      expect(await created).toBe('created');
    });

    it('fetches the options again after the name changed', async () => {
      await openInvitation();
      const prepared = service.preparePasskey();
      await answerOptions();
      await prepared;

      service.setName('Ana Maria');
      const refetched = service.preparePasskey();
      const options = await requestTo('/api/invitations/current/passkey-creation-options');
      expect(options.request.body).toEqual({ name: 'Ana Maria' });
      options.flush(creationOptions);
      await refetched;

      expect(passkeys.create).not.toHaveBeenCalled();
    });

    it('waits for a preparation in flight instead of requesting twice', async () => {
      await openInvitation();
      void service.preparePasskey();
      const created = service.createPasskey();

      await answerOptions();
      (await requestTo('/api/invitations/current/acceptance')).flush(
        { recoveryKey, organizationId },
        { status: 201, statusText: 'Created' },
      );

      expect(await created).toBe('created');
    });

    it('prepares new options after a cancelled attempt so a retry is immediate', async () => {
      await openInvitation();
      passkeys.create.mockRejectedValueOnce(new PasskeyError('cancelled'));
      const created = service.createPasskey();
      await answerOptions();
      expect(await created).toBe('cancelled');

      (await requestTo('/api/invitations/current/passkey-creation-options')).flush(creationOptions);
      await new Promise<void>((resolve) => setTimeout(resolve));

      const retried = service.createPasskey();

      expect(passkeys.create).toHaveBeenCalledTimes(2);
      (await requestTo('/api/invitations/current/acceptance')).flush(
        { recoveryKey, organizationId },
        { status: 201, statusText: 'Created' },
      );
      expect(await retried).toBe('created');
    });

    it.each<[PasskeyError['failure']]>([['cancelled'], ['failed'], ['unsupported']])(
      'reports %s without calling the acceptance endpoint',
      async (failure) => {
        await openInvitation();
        passkeys.create.mockRejectedValue(new PasskeyError(failure));

        const created = service.createPasskey();
        await answerOptions();

        expect(await created).toBe(failure);
        controller.expectNone('/api/invitations/current/acceptance');
        if (failure !== 'unsupported') {
          (await requestTo('/api/invitations/current/passkey-creation-options')).flush(
            creationOptions,
          );
        }
        expect(service.recoveryKey()).toBeNull();
      },
    );

    it('sends the user back to the name step with the server field errors', async () => {
      await openInvitation();

      const created = service.createPasskey();
      (await requestTo('/api/antiforgery/token')).flush(null);
      (await requestTo('/api/invitations/current/passkey-creation-options')).flush(
        { code: 'account.name.tooLong', errors: { name: ['account.name.tooLong'] } },
        { status: 400, statusText: 'Bad Request' },
      );

      expect(await created).toBe('name');
      expect(service.takeNameProblems()).toEqual(['account.name.tooLong']);
      expect(service.takeNameProblems()).toEqual([]);
    });

    it('reports a rejected attestation as a failed passkey', async () => {
      await openInvitation();

      const created = service.createPasskey();
      await answerOptions();
      (await requestTo('/api/invitations/current/acceptance')).flush(
        { code: 'invitation.passkeyFailed' },
        { status: 400, statusText: 'Bad Request' },
      );

      expect(await created).toBe('failed');
      (await requestTo('/api/invitations/current/passkey-creation-options')).flush(creationOptions);
    });

    it('moves to the link state when the invitation stopped being valid', async () => {
      await openInvitation();

      const created = service.createPasskey();
      await answerOptions();
      (await requestTo('/api/invitations/current/acceptance')).flush(
        { code: 'invitation.invalid' },
        { status: 400, statusText: 'Bad Request' },
      );

      expect(await created).toBe('link');
      expect(service.state()).toBe('invalid');
    });

    it('reports other problems with their own code', async () => {
      await openInvitation();

      const created = service.createPasskey();
      (await requestTo('/api/antiforgery/token')).flush(null);
      (await requestTo('/api/invitations/current/passkey-creation-options')).flush(
        { code: 'antiforgery.invalid' },
        { status: 400, statusText: 'Bad Request' },
      );

      expect(await created).toBe('error');
      expect(service.problemCode()).toBe('antiforgery.invalid');
    });
  });

  describe('acknowledgeRecoveryKey', () => {
    it('posts the acknowledgment and forgets the key', async () => {
      const acknowledged = service.acknowledgeRecoveryKey();

      (await requestTo('/api/account/recovery-key/acknowledgment')).flush(null, {
        status: 204,
        statusText: 'No Content',
      });

      expect(await acknowledged).toBe(true);
      expect(service.recoveryKey()).toBeNull();
    });

    it('reports the problem when the session is gone', async () => {
      const acknowledged = service.acknowledgeRecoveryKey();

      (await requestTo('/api/account/recovery-key/acknowledgment')).flush(
        { code: 'authentication.required' },
        { status: 401, statusText: 'Unauthorized' },
      );

      expect(await acknowledged).toBe(false);
      expect(service.problemCode()).toBe('authentication.required');
    });
  });

  describe('existing account', () => {
    const organizationSummary = {
      kind: 'organization',
      email: 'ana@example.com',
      expiresAt: '2026-12-02T10:00:00Z',
      organizationName: 'Acme',
      accountExists: true,
    };

    it('exposes the organization name and whether the account exists', async () => {
      const opened = service.open();
      (await requestTo('/api/invitations/current')).flush(organizationSummary);
      await opened;

      expect(service.organizationName()).toBe('Acme');
      expect(service.existingAccount()).toBe(true);
    });

    it('treats a member invitation like an organization invitation and exposes the role', async () => {
      const opened = service.open();
      (await requestTo('/api/invitations/current')).flush({
        ...organizationSummary,
        kind: 'member',
        organizationRole: 'administrator',
        accountExists: false,
      });
      await opened;

      expect(service.memberInvitation()).toBe(true);
      expect(service.forOrganization()).toBe(true);
      expect(service.organizationName()).toBe('Acme');
      expect(service.organizationRole()).toBe('administrator');
      expect(service.existingAccount()).toBe(false);
    });

    it('does not take the installer invitation for an organization one', async () => {
      const opened = service.open();
      (await requestTo('/api/invitations/current')).flush({
        kind: 'installer',
        email: 'ana@example.com',
        expiresAt: '2026-12-02T10:00:00Z',
        organizationName: null,
        accountExists: false,
        organizationRole: 'member',
      });
      await opened;

      expect(service.forOrganization()).toBe(false);
      expect(service.memberInvitation()).toBe(false);
      expect(service.organizationName()).toBeNull();
    });

    it('reports the signed in account', async () => {
      const account = service.currentAccount();

      (await requestTo('/api/account/security')).flush({ email: 'ana@example.com' });

      expect(await account).toEqual({ kind: 'signedIn', email: 'ana@example.com' });
    });

    it.each([
      [401, 'signedOut'],
      [500, 'error'],
    ])('maps a %i answer to %s', async (status, kind) => {
      const account = service.currentAccount();

      (await requestTo('/api/account/security')).flush(
        { code: 'problem.generic' },
        { status, statusText: 'Failure' },
      );

      expect(await account).toEqual({ kind });
    });

    it('joins the organization and returns its id', async () => {
      const joined = service.join();

      (await requestTo('/api/antiforgery/token')).flush(null);
      (await requestTo('/api/invitations/current/membership')).flush({ organizationId });

      expect(await joined).toEqual({ kind: 'joined', organizationId });
    });

    it.each([
      [401, 'authentication.required', 'signedOut'],
      [403, 'invitation.wrongAccount', 'wrongAccount'],
      [400, 'invitation.invalid', 'link'],
      [410, 'invitation.expired', 'link'],
    ])('maps %i %s to %s', async (status, code, kind) => {
      const joined = service.join();

      (await requestTo('/api/antiforgery/token')).flush(null);
      (await requestTo('/api/invitations/current/membership')).flush(
        { code },
        { status, statusText: code },
      );

      expect(await joined).toEqual({ kind });
    });

    it('reports another failure with its code', async () => {
      const joined = service.join();

      (await requestTo('/api/antiforgery/token')).flush(null);
      (await requestTo('/api/invitations/current/membership')).flush(
        { code: 'rateLimit.unavailable' },
        { status: 503, statusText: 'Unavailable' },
      );

      expect(await joined).toEqual({ kind: 'failed', problemCode: 'rateLimit.unavailable' });
    });

    it('signs out', async () => {
      const done = service.signOut();

      (await requestTo('/api/auth/sign-out')).flush(null, {
        status: 204,
        statusText: 'No Content',
      });

      expect(await done).toBe(true);
    });

    it('reports a failed sign out', async () => {
      const done = service.signOut();

      (await requestTo('/api/auth/sign-out')).flush(null, { status: 500, statusText: 'Failure' });

      expect(await done).toBe(false);
    });
  });
});
