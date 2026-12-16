import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { CurrentAccount } from './current-account';

const security = {
  name: 'Ana Installer',
  email: 'ana@example.test',
  totpEnabled: false,
  recoveryKeyCreatedAt: null,
  recoveryKeyAcknowledged: true,
  isPlatformAdministrator: true,
};
const profile = {
  accountId: 'account-1',
  name: 'Ana Installer',
  email: 'ana@example.test',
  photoVersion: 'v1',
  language: 'en',
  appearance: 'System',
  version: 1,
};

describe('CurrentAccount', () => {
  let service: CurrentAccount;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(CurrentAccount);
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    controller.verify();
  });

  function answer(nextSecurity = security, nextProfile = profile): void {
    controller.expectOne('/api/account/security').flush(nextSecurity);
    controller.expectOne('/api/account/profile').flush(nextProfile);
  }

  it('exposes the name, e-mail, administrator flag and photo after loading', async () => {
    expect(service.state()).toBe('idle');

    const loading = service.load();
    expect(service.state()).toBe('loading');
    answer();
    await loading;

    expect(service.state()).toBe('ready');
    expect(service.name()).toBe('Ana Installer');
    expect(service.email()).toBe('ana@example.test');
    expect(service.isPlatformAdministrator()).toBe(true);
    expect(service.accountId()).toBe('account-1');
    expect(service.photoVersion()).toBe('v1');
  });

  it('loads once while a load is running and once more only on reload', async () => {
    const first = service.load();
    const second = service.load();
    answer();
    await Promise.all([first, second]);
    await service.load();

    const reloading = service.reload();
    answer(security, { ...profile, photoVersion: 'v2' });
    await reloading;

    expect(service.photoVersion()).toBe('v2');
  });

  it('keeps the shown account while a reload fails', async () => {
    const loading = service.load();
    answer();
    await loading;

    const reloading = service.reload();
    controller
      .expectOne('/api/account/security')
      .flush({ code: 'problem.generic' }, { status: 500, statusText: 'Error' });
    controller.expectOne('/api/account/profile').flush(profile);
    await reloading;

    expect(service.state()).toBe('ready');
    expect(service.name()).toBe('Ana Installer');
  });

  it('reports an error when the first load fails', async () => {
    const loading = service.load();
    controller
      .expectOne('/api/account/security')
      .flush({ code: 'problem.generic' }, { status: 500, statusText: 'Error' });
    controller.expectOne('/api/account/profile').flush(profile);
    await loading;

    expect(service.state()).toBe('error');
    expect(service.name()).toBeNull();
    expect(service.isPlatformAdministrator()).toBe(false);
  });

  it('forgets everything on clear and ignores answers that arrive afterwards', async () => {
    const loading = service.load();
    service.clear();
    answer();
    await loading;

    expect(service.state()).toBe('idle');
    expect(service.name()).toBeNull();
  });
});
