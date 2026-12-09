import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { Members } from './members';

describe('Members', () => {
  let service: Members;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'pt-BR' },
      ],
    });
    service = TestBed.inject(Members);
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    controller.verify();
  });

  async function answer(
    url: string,
    body: object | null,
    status = 200,
    headers: Record<string, string> = {},
  ) {
    await Promise.resolve();
    const request = controller.expectOne(url);
    request.flush(body, { status, statusText: 'Status', headers });

    return request.request;
  }

  const detail = { accountId: 'm1', role: 'member', version: '7' };

  it('lists a page of members and converts the paging numbers', async () => {
    const result = service.listMembers('org-1', 2);

    await answer('/api/organizations/org-1/members?page=2', {
      items: [],
      page: '2',
      pageSize: '20',
      total: '75',
      viewerRole: 'member',
    });

    expect(await result).toEqual({
      kind: 'loaded',
      value: { items: [], page: 2, total: 75, viewerRole: 'member' },
    });
  });

  it('lists blocked members and pending invitations', async () => {
    const blocked = service.listBlocked('org-1', 1);
    await answer('/api/organizations/org-1/blocked-members?page=1', {
      items: [],
      page: '1',
      pageSize: '20',
      total: '0',
      viewerRole: 'administrator',
    });
    const pending = service.listPending('org-1', 3);
    await answer('/api/organizations/org-1/invitations?page=3', {
      items: [],
      page: '3',
      pageSize: '20',
      total: '120',
    });

    expect(await blocked).toMatchObject({ kind: 'loaded', value: { total: 0 } });
    expect(await pending).toEqual({
      kind: 'loaded',
      value: { items: [], page: 3, total: 120 },
    });
  });

  it.each([
    [403, 'authorization.forbidden', 'lostAccess'],
    [404, 'organization.notFound', 'lostAccess'],
    [404, 'membership.notFound', 'memberGone'],
    [500, 'problem.generic', 'failed'],
  ])('maps a %i %s answer to %s', async (status, code, kind) => {
    const result = service.detail('org-1', 'm1');

    await answer('/api/organizations/org-1/members/m1', { code }, status);

    expect(await result).toEqual({ kind });
  });

  it('loads the detail of a member', async () => {
    const result = service.detail('org-1', 'm1');

    await answer('/api/organizations/org-1/members/m1', detail);

    expect(await result).toEqual({ kind: 'loaded', value: detail });
  });

  it('changes a role with the loaded version in If-Match', async () => {
    const result = service.changeRole('org-1', 'm1', 'administrator', '7');

    const request = await answer('/api/organizations/org-1/members/m1/role', detail);

    expect(request.method).toBe('PUT');
    expect(request.headers.get('If-Match')).toBe('7');
    expect(request.body).toEqual({ role: 'administrator' });
    expect(await result).toEqual({ kind: 'changed', member: detail });
  });

  it('blocks and unblocks with the loaded version', async () => {
    const block = service.block('org-1', 'm1', 7);
    const blockRequest = await answer('/api/organizations/org-1/members/m1/block', detail);
    const unblock = service.unblock('org-1', 'm1', 8);
    const unblockRequest = await answer('/api/organizations/org-1/members/m1/block', detail);

    expect(blockRequest.method).toBe('POST');
    expect(blockRequest.headers.get('If-Match')).toBe('7');
    expect(unblockRequest.method).toBe('DELETE');
    expect(unblockRequest.headers.get('If-Match')).toBe('8');
    expect(await block).toMatchObject({ kind: 'changed' });
    expect(await unblock).toMatchObject({ kind: 'changed' });
  });

  it('removes a member with the loaded version', async () => {
    const result = service.remove('org-1', 'm1', '7');

    const request = await answer('/api/organizations/org-1/members/m1', null, 204);

    expect(request.method).toBe('DELETE');
    expect(request.headers.get('If-Match')).toBe('7');
    expect(await result).toEqual({ kind: 'removed' });
  });

  it('reports a stale version', async () => {
    const result = service.remove('org-1', 'm1', '7');

    await answer(
      '/api/organizations/org-1/members/m1',
      { code: 'membership.versionMismatch' },
      412,
    );

    expect(await result).toEqual({ kind: 'versionMismatch' });
  });

  it.each([
    ['membership.self', 409],
    ['membership.lastAdministrator', 409],
  ])('reports %s as a failure the screen can say', async (code, status) => {
    const result = service.changeRole('org-1', 'm1', 'member', '7');

    await answer('/api/organizations/org-1/members/m1/role', { code }, status);

    expect(await result).toEqual({ kind: 'failed', problemCode: code });
  });

  it('reports a rate limit with its countdown', async () => {
    const result = service.block('org-1', 'm1', '7');

    await answer('/api/organizations/org-1/members/m1/block', { code: 'rateLimit.exceeded' }, 429, {
      'Retry-After': '30',
    });

    expect(await result).toEqual({ kind: 'rateLimited', retryAfterSeconds: 30 });
  });

  it('invites in the language of the page', async () => {
    const result = service.invite('org-1', 'ana@example.com', 'member');

    const request = await answer(
      '/api/organizations/org-1/invitations',
      { invitationId: 'i1' },
      201,
    );

    expect(request.method).toBe('POST');
    expect(request.body).toEqual({ email: 'ana@example.com', role: 'member', language: 'pt-BR' });
    expect(await result).toEqual({ kind: 'done' });
  });

  it('reports a rejected address, a pending invitation and a membership', async () => {
    const rejected = service.invite('org-1', 'bo', 'member');
    await answer('/api/organizations/org-1/invitations', { code: 'invitation.email.format' }, 400);
    const pending = service.invite('org-1', 'ana@example.com', 'member');
    await answer(
      '/api/organizations/org-1/invitations',
      { code: 'invitation.alreadyPending' },
      409,
    );
    const member = service.invite('org-1', 'ana@example.com', 'member');
    await answer('/api/organizations/org-1/invitations', { code: 'membership.alreadyMember' }, 409);

    expect(await rejected).toEqual({ kind: 'emailRejected' });
    expect(await pending).toEqual({ kind: 'failed', problemCode: 'invitation.alreadyPending' });
    expect(await member).toEqual({ kind: 'failed', problemCode: 'membership.alreadyMember' });
  });

  it('resends, changes the address of and cancels an invitation', async () => {
    const resend = service.resend('org-1', 'i1');
    const resendRequest = await answer('/api/organizations/org-1/invitations/i1/resend', null, 204);
    const change = service.changeRecipient('org-1', 'i1', 'bo@example.com');
    const changeRequest = await answer('/api/organizations/org-1/invitations/i1', null, 204);
    const cancel = service.cancel('org-1', 'i1');
    const cancelRequest = await answer('/api/organizations/org-1/invitations/i1', null, 204);

    expect(resendRequest.method).toBe('POST');
    expect(changeRequest.method).toBe('PUT');
    expect(changeRequest.body).toEqual({ email: 'bo@example.com' });
    expect(cancelRequest.method).toBe('DELETE');
    expect(await resend).toEqual({ kind: 'done' });
    expect(await change).toEqual({ kind: 'done' });
    expect(await cancel).toEqual({ kind: 'done' });
  });

  it.each([
    [403, 'authorization.forbidden', 'lostAccess'],
    [404, 'organization.notFound', 'lostAccess'],
    [404, 'membership.notFound', 'failed'],
  ])('maps a %i %s answer to a change as %s', async (status, code, kind) => {
    const result = service.changeRole('org-1', 'm1', 'member', '7');

    await answer('/api/organizations/org-1/members/m1/role', { code }, status);

    expect(await result).toMatchObject({ kind });
  });

  it.each([
    [403, 'authorization.forbidden', 'lostAccess'],
    [404, 'organization.notFound', 'lostAccess'],
    [404, 'membership.notFound', 'failed'],
  ])('maps a %i %s answer to a removal as %s', async (status, code, kind) => {
    const result = service.remove('org-1', 'm1', '7');

    await answer('/api/organizations/org-1/members/m1', { code }, status);

    expect(await result).toMatchObject({ kind });
  });

  it.each([
    [403, 'authorization.forbidden', 'lostAccess'],
    [404, 'organization.notFound', 'lostAccess'],
    [404, 'invitation.notFound', 'failed'],
  ])('maps a %i %s answer to an invitation action as %s', async (status, code, kind) => {
    const invite = service.invite('org-1', 'ana@example.com', 'member');
    await answer('/api/organizations/org-1/invitations', { code }, status);
    const cancel = service.cancel('org-1', 'i1');
    await answer('/api/organizations/org-1/invitations/i1', { code }, status);

    expect(await invite).toMatchObject({ kind: code === 'invitation.notFound' ? 'failed' : kind });
    expect(await cancel).toMatchObject({ kind });
  });
});
