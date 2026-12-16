import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { MyOrganizations } from './my-organizations';

const organization = {
  organizationId: 'a',
  name: 'Acme',
  status: 'active',
  logoVersion: null,
  needsConfiguration: false,
  ready: true,
  role: 'member',
};

describe('MyOrganizations', () => {
  let service: MyOrganizations;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(MyOrganizations);
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    controller.verify();
  });

  it('keeps the list in a signal after reloading', async () => {
    const loading = service.reload();
    controller.expectOne('/api/organizations').flush({ items: [organization] });

    expect(await loading).toEqual([organization]);
    expect(service.items()).toEqual([organization]);
  });

  it('answers nothing and keeps no list when the request fails', async () => {
    const loading = service.reload();
    controller
      .expectOne('/api/organizations')
      .flush({ code: 'problem.generic' }, { status: 500, statusText: 'Error' });

    expect(await loading).toBeNull();
    expect(service.items()).toBeNull();
  });

  it('reuses the loaded list on load and fetches again on reload', async () => {
    const first = service.load();
    controller.expectOne('/api/organizations').flush({ items: [organization] });
    await first;

    expect(await service.load()).toEqual([organization]);

    const second = service.reload();
    controller.expectOne('/api/organizations').flush({ items: [] });

    expect(await second).toEqual([]);
    expect(service.items()).toEqual([]);
  });

  it('forgets the list and ignores an answer that arrives after clearing', async () => {
    const loading = service.reload();
    service.clear();
    controller.expectOne('/api/organizations').flush({ items: [organization] });
    await loading;

    expect(service.items()).toBeNull();
  });
});
