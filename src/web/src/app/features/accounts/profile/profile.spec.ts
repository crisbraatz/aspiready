import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { Profile } from './profile';

const profile = {
  accountId: '0193',
  name: 'Ana Souza',
  email: 'ana@example.test',
  photoVersion: null,
  language: 'en',
  appearance: 'System',
  version: 3,
};

describe('Profile', () => {
  let controller: HttpTestingController;
  let service: Profile;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    service = TestBed.inject(Profile);
  });

  afterEach(() => {
    controller.verify();
  });

  it('loads the profile', async () => {
    const loading = service.load();
    controller.expectOne('/api/account/profile').flush(profile);

    expect(await loading).toEqual({ kind: 'loaded', profile });
  });

  it('reports a failed load', async () => {
    const loading = service.load();
    controller.expectOne('/api/account/profile').flush(null, { status: 500, statusText: 'Error' });

    expect(await loading).toEqual({ kind: 'failed' });
  });

  it('sends the name with the version in If-Match', async () => {
    const changing = service.changeName('Ana', 3);
    const request = controller.expectOne('/api/account/name');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.headers.get('If-Match')).toBe('3');
    expect(request.request.body).toEqual({ name: 'Ana' });
    expect(await changing).toEqual({ kind: 'changed' });
  });

  it('maps a name problem to the field', async () => {
    const changing = service.changeName('', 3);
    controller.expectOne('/api/account/name').flush(
      {
        status: 400,
        code: 'account.name.required',
        errors: { name: ['account.name.required'] },
      },
      {
        status: 400,
        statusText: 'Bad Request',
        headers: { 'Content-Type': 'application/problem+json' },
      },
    );

    expect(await changing).toEqual({ kind: 'nameRejected', problemCode: 'account.name.required' });
  });

  it('maps a stale version', async () => {
    const changing = service.changeName('Ana', 1);
    controller.expectOne('/api/account/name').flush(
      { status: 412, code: 'account.versionMismatch' },
      {
        status: 412,
        statusText: 'Precondition Failed',
        headers: { 'Content-Type': 'application/problem+json' },
      },
    );

    expect(await changing).toEqual({ kind: 'versionMismatch' });
  });

  it('maps the rate limit with its retry time', async () => {
    const changing = service.changeName('Ana', 3);
    controller.expectOne('/api/account/name').flush(
      { status: 429, code: 'rateLimit.exceeded' },
      {
        status: 429,
        statusText: 'Too Many Requests',
        headers: { 'Content-Type': 'application/problem+json', 'Retry-After': '45' },
      },
    );

    expect(await changing).toEqual({ kind: 'rateLimited', retryAfterSeconds: 45 });
  });

  it('uploads the photo as the raw body with the version in If-Match', async () => {
    const photo = new Blob([new Uint8Array([1, 2, 3])], { type: 'image/png' });

    const uploading = service.uploadPhoto(photo, 3);
    const request = controller.expectOne('/api/account/photo');
    request.flush({ photoVersion: '0193' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.headers.get('If-Match')).toBe('3');
    expect(request.request.body).toBe(photo);
    expect(await uploading).toEqual({ kind: 'saved' });
  });

  it('removes the photo with the version in If-Match', async () => {
    const removing = service.removePhoto(4);
    const request = controller.expectOne('/api/account/photo');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('DELETE');
    expect(request.request.headers.get('If-Match')).toBe('4');
    expect(await removing).toEqual({ kind: 'saved' });
  });

  it.each([
    ['upload', () => service.uploadPhoto(new Blob(), 1)],
    ['removal', () => service.removePhoto(1)],
  ])('maps a stale version on %s', async (_name, run) => {
    const running = run();
    controller.expectOne('/api/account/photo').flush(
      { status: 412, code: 'account.versionMismatch' },
      {
        status: 412,
        statusText: 'Precondition Failed',
        headers: { 'Content-Type': 'application/problem+json' },
      },
    );

    expect(await running).toEqual({ kind: 'versionMismatch' });
  });

  it('maps a rejected photo to its problem code', async () => {
    const uploading = service.uploadPhoto(new Blob(), 1);
    controller.expectOne('/api/account/photo').flush(
      { status: 400, code: 'account.photo.tooLarge' },
      {
        status: 400,
        statusText: 'Bad Request',
        headers: { 'Content-Type': 'application/problem+json' },
      },
    );

    expect(await uploading).toEqual({ kind: 'failed', problemCode: 'account.photo.tooLarge' });
  });

  it('maps the rate limit of the photo with its retry time', async () => {
    const uploading = service.uploadPhoto(new Blob(), 1);
    controller.expectOne('/api/account/photo').flush(
      { status: 429, code: 'rateLimit.exceeded' },
      {
        status: 429,
        statusText: 'Too Many Requests',
        headers: { 'Content-Type': 'application/problem+json', 'Retry-After': '30' },
      },
    );

    expect(await uploading).toEqual({ kind: 'rateLimited', retryAfterSeconds: 30 });
  });
});
