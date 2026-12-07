import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { AccountSecurity } from './account-security';

const summary = {
  name: 'Ana Installer',
  email: 'installer@example.test',
  totpEnabled: false,
  recoveryKeyCreatedAt: '2026-12-01T12:12:00Z',
  recoveryKeyAcknowledged: true,
};
const sessions = [
  {
    id: 'current',
    browser: 'Chrome',
    operatingSystem: 'macOS',
    createdAt: '2026-12-02T14:05:00Z',
    lastUsedAt: '2026-12-02T14:05:00Z',
    isCurrent: true,
  },
  {
    id: 'other',
    browser: 'Safari',
    operatingSystem: 'iOS',
    createdAt: '2026-12-01T09:12:00Z',
    lastUsedAt: '2026-12-01T18:40:00Z',
    isCurrent: false,
  },
];

describe('AccountSecurity', () => {
  let controller: HttpTestingController;
  let service: AccountSecurity;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    service = TestBed.inject(AccountSecurity);
  });

  afterEach(() => {
    controller.verify();
  });

  async function answerLoad(
    answers: { summary?: object; sessions?: object[]; status?: number } = {},
  ): Promise<void> {
    const status = answers.status ?? 200;
    const security = await vi.waitFor(() => controller.expectOne('/api/account/security'));
    const list = await vi.waitFor(() => controller.expectOne('/api/account/sessions'));
    security.flush(answers.summary ?? summary, { status, statusText: 'Status' });
    list.flush(answers.sessions ?? sessions, { status, statusText: 'Status' });
  }

  it('loads the summary and the sessions', async () => {
    const loading = service.load();
    expect(service.state()).toBe('loading');
    await answerLoad();
    await loading;

    expect(service.state()).toBe('ready');
    expect(service.summary()).toEqual(summary);
    expect(service.sessions()).toEqual(sessions);
  });

  it('reports a failed load and loads again on request', async () => {
    const failing = service.load();
    await answerLoad({ status: 503, summary: { code: 'rateLimit.unavailable' }, sessions: [] });
    await failing;

    expect(service.state()).toBe('error');

    const retrying = service.load();
    await answerLoad();
    await retrying;

    expect(service.state()).toBe('ready');
  });

  it('ends one session and shows the list without it', async () => {
    const ending = service.endSession('other');
    expect(service.pending()).toBe('other');
    controller.expectOne('/api/account/sessions/other').flush(null, {
      status: 204,
      statusText: 'No Content',
    });
    const list = await vi.waitFor(() => controller.expectOne('/api/account/sessions'));
    list.flush([sessions[0]]);
    const security = await vi.waitFor(() => controller.expectOne('/api/account/security'));
    security.flush(summary);
    await ending;

    expect(service.result()).toEqual({ kind: 'sessionEnded' });
    expect(service.sessions()).toEqual([sessions[0]]);
    expect(service.pending()).toBeNull();
  });

  it('treats a session that is already gone as ended', async () => {
    const ending = service.endSession('gone');
    controller
      .expectOne('/api/account/sessions/gone')
      .flush({ code: 'session.notFound' }, { status: 404, statusText: 'Not Found' });
    await answerLoad();
    await ending;

    expect(service.result()).toEqual({ kind: 'sessionEnded' });
  });

  it('reports a failure to end a session', async () => {
    const ending = service.endSession('other');
    controller
      .expectOne('/api/account/sessions/other')
      .flush({ code: 'rateLimit.unavailable' }, { status: 503, statusText: 'Unavailable' });
    await answerLoad();
    await ending;

    expect(service.result()).toEqual({ kind: 'failed', problemCode: 'rateLimit.unavailable' });
  });

  it('ends the other sessions and refreshes the list', async () => {
    const ending = service.endOtherSessions();
    expect(service.pending()).toBe('others');
    controller
      .expectOne('/api/account/sessions/end-others')
      .flush(null, { status: 204, statusText: 'No Content' });
    await answerLoad({ sessions: [sessions[0]] });
    await ending;

    expect(service.result()).toEqual({ kind: 'otherSessionsEnded' });
    expect(service.sessions()).toEqual([sessions[0]]);
  });

  it('reports a failure to end the other sessions', async () => {
    const ending = service.endOtherSessions();
    controller
      .expectOne('/api/account/sessions/end-others')
      .flush({ code: 'antiforgery.invalid' }, { status: 400, statusText: 'Bad Request' });
    await answerLoad();
    await ending;

    expect(service.result()).toEqual({ kind: 'failed', problemCode: 'antiforgery.invalid' });
  });

  it('signs out', async () => {
    const signingOut = service.signOut();
    controller
      .expectOne('/api/auth/sign-out')
      .flush(null, { status: 204, statusText: 'No Content' });

    expect(await signingOut).toBe(true);
  });

  it('keeps the page when signing out fails', async () => {
    const signingOut = service.signOut();
    controller
      .expectOne('/api/auth/sign-out')
      .flush({ code: 'problem.generic' }, { status: 500, statusText: 'Error' });

    expect(await signingOut).toBe(false);
    expect(service.result()).toEqual({ kind: 'failed', problemCode: 'problem.generic' });
    expect(service.pending()).toBeNull();
  });
});
