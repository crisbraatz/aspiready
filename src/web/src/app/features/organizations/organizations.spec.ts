import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { problemDetailsInterceptor } from '../../core/http/problem-details-interceptor';
import { Organizations } from './organizations';

const id = '0193-a';

describe('Organizations', () => {
  let service: Organizations;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    service = TestBed.inject(Organizations);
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

  const organization = {
    organizationId: id,
    name: 'Acme',
    status: 'needsConfiguration',
    ready: true,
    logoVersion: null,
    version: 7,
  };

  it('finds the oldest organization that is ready and needs configuration', async () => {
    const found = service.findNeedingConfiguration();
    await answer('/api/organizations', {
      items: [
        { organizationId: 'a', needsConfiguration: true, ready: false, role: 'administrator' },
        { organizationId: 'm', needsConfiguration: true, ready: true, role: 'member' },
        { organizationId: 'b', needsConfiguration: true, ready: true, role: 'administrator' },
        { organizationId: 'c', needsConfiguration: true, ready: true, role: 'administrator' },
      ],
    });

    expect((await found)?.organizationId).toBe('b');
  });

  it('ignores organizations the person only belongs to as a member', async () => {
    const found = service.findNeedingConfiguration();
    await answer('/api/organizations', {
      items: [{ organizationId: 'm', needsConfiguration: true, ready: true, role: 'member' }],
    });

    expect(await found).toBeNull();
  });

  it('answers nothing when the list cannot be read', async () => {
    const found = service.findNeedingConfiguration();
    await answer('/api/organizations', { code: 'authentication.required' }, 401);

    expect(await found).toBeNull();
  });

  it('loads an organization and tells a missing one apart from a failure', async () => {
    const loaded = service.load(id);
    await answer(`/api/organizations/${id}`, organization);
    expect(await loaded).toEqual({ kind: 'loaded', organization });

    const missing = service.load(id);
    await answer(`/api/organizations/${id}`, { code: 'organization.notFound' }, 404);
    expect(await missing).toEqual({ kind: 'notFound' });

    const forbidden = service.load(id);
    await answer(`/api/organizations/${id}`, { code: 'authorization.forbidden' }, 403);
    expect(await forbidden).toEqual({ kind: 'forbidden' });

    const failed = service.load(id);
    await answer(`/api/organizations/${id}`, {}, 500);
    expect(await failed).toEqual({ kind: 'failed' });
  });

  it('configures with the cleaned name', async () => {
    const outcome = service.configure(id, 'Acme');
    const request = await answer(`/api/organizations/${id}/configuration`, null, 204);

    expect(request.body).toEqual({ name: 'Acme' });
    expect(await outcome).toEqual({ kind: 'configured' });
  });

  it.each([
    ['organization.name.taken', 409, { name: ['organization.name.taken'] }],
    ['organization.name.required', 400, { name: ['organization.name.required'] }],
  ])('reports %s as a rejected name', async (code, status, errors) => {
    const outcome = service.configure(id, 'Acme');
    await answer(`/api/organizations/${id}/configuration`, { code, errors }, status);

    expect(await outcome).toEqual({ kind: 'nameRejected', problemCode: code });
  });

  it('reports an organization that is already configured and one that is preparing', async () => {
    const configured = service.configure(id, 'Acme');
    await answer(
      `/api/organizations/${id}/configuration`,
      { code: 'organization.alreadyConfigured' },
      409,
    );
    expect(await configured).toEqual({ kind: 'alreadyConfigured' });

    const preparing = service.configure(id, 'Acme');
    await answer(`/api/organizations/${id}/configuration`, { code: 'organization.preparing' }, 409);
    expect(await preparing).toEqual({ kind: 'failed', problemCode: 'organization.preparing' });
  });

  it('reports a rate-limited configuration with the seconds to wait', async () => {
    const outcome = service.configure(id, 'Acme');
    await answer(`/api/organizations/${id}/configuration`, { code: 'rateLimit.exceeded' }, 429, {
      'Retry-After': '90',
    });

    expect(await outcome).toEqual({ kind: 'rateLimited', retryAfterSeconds: 90 });
  });

  it('reports a rate-limited rename with the seconds to wait', async () => {
    const outcome = service.rename(id, 'Beta', 7);
    await answer(`/api/organizations/${id}/name`, { code: 'rateLimit.exceeded' }, 429, {
      'Retry-After': '45',
    });

    expect(await outcome).toEqual({ kind: 'rateLimited', retryAfterSeconds: 45 });
  });

  it('renames with the row version in If-Match', async () => {
    const outcome = service.rename(id, 'Beta', 7);
    const request = await answer(`/api/organizations/${id}/name`, null, 204);

    expect(request.headers.get('If-Match')).toBe('7');
    expect(await outcome).toEqual({ kind: 'renamed' });
  });

  it('reports a stale version on rename', async () => {
    const outcome = service.rename(id, 'Beta', 7);
    await answer(`/api/organizations/${id}/name`, { code: 'organization.versionMismatch' }, 412);

    expect(await outcome).toEqual({ kind: 'versionMismatch' });
  });

  it('uploads the logo as the body with If-Match', async () => {
    const logo = new Blob([new Uint8Array([1])], { type: 'image/png' });
    const outcome = service.uploadLogo(id, logo, '9');
    const request = await answer(`/api/organizations/${id}/logo`, { logoVersion: 'v' });

    expect(request.method).toBe('PUT');
    expect(request.headers.get('If-Match')).toBe('9');
    expect(request.body).toBe(logo);
    expect(await outcome).toEqual({ kind: 'saved' });
  });

  it('maps upload failures', async () => {
    const logo = new Blob([new Uint8Array([1])], { type: 'image/png' });
    const url = `/api/organizations/${id}/logo`;

    const stale = service.uploadLogo(id, logo, 1);
    await answer(url, { code: 'organization.versionMismatch' }, 412);
    expect(await stale).toEqual({ kind: 'versionMismatch' });

    const limited = service.uploadLogo(id, logo, 1);
    await answer(url, { code: 'rateLimit.exceeded' }, 429, { 'Retry-After': '120' });
    expect(await limited).toEqual({ kind: 'rateLimited', retryAfterSeconds: 120 });

    const storage = service.uploadLogo(id, logo, 1);
    await answer(url, { code: 'storage.unavailable' }, 503);
    expect(await storage).toEqual({ kind: 'failed', problemCode: 'storage.unavailable' });
  });

  it('removes the logo with If-Match', async () => {
    const outcome = service.removeLogo(id, 3);
    const request = await answer(`/api/organizations/${id}/logo`, null, 204);

    expect(request.method).toBe('DELETE');
    expect(request.headers.get('If-Match')).toBe('3');
    expect(await outcome).toEqual({ kind: 'saved' });
  });
});
