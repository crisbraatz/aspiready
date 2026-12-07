import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it, vi } from 'vitest';

import { SupportContactsResponse } from '../../api/generated/model';
import { problemDetailsInterceptor } from '../../core/http/problem-details-interceptor';
import { SupportContactsLoader } from './support-contacts-loader';

describe('SupportContactsLoader', () => {
  function setUp(locale = 'en'): {
    controller: HttpTestingController;
    loader: SupportContactsLoader;
  } {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: locale },
      ],
    });

    return {
      controller: TestBed.inject(HttpTestingController),
      loader: TestBed.inject(SupportContactsLoader),
    };
  }

  it('loads the support contacts for the page language', async () => {
    const { controller, loader } = setUp();

    const outcome = loader.load();
    const pending = await vi.waitFor(() => controller.expectOne('/api/support?language=en'));
    const contacts: SupportContactsResponse = {
      email: 'help@example.org',
      link: null,
      message: 'Call us.',
    };
    pending.flush(contacts);

    expect(await outcome).toBe('ready');
    expect(loader.contacts()).toEqual(contacts);
  });

  it('reports support contacts that cannot be loaded', async () => {
    const { controller, loader } = setUp();

    const outcome = loader.load();
    const pending = await vi.waitFor(() => controller.expectOne('/api/support?language=en'));
    pending.flush({ code: 'rateLimit.unavailable' }, { status: 503, statusText: 'Failure' });

    expect(await outcome).toBe('unavailable');
    expect(loader.problemCode()).toBe('rateLimit.unavailable');
  });

  it('asks for the support contacts in the page language', async () => {
    const { controller, loader } = setUp('pt-BR');

    const outcome = loader.load();
    const pending = await vi.waitFor(() => controller.expectOne('/api/support?language=pt-BR'));
    pending.flush({ email: null, link: null, message: null } satisfies SupportContactsResponse);

    expect(await outcome).toBe('ready');
    controller.verify();
  });
});
