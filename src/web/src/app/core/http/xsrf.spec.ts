import { HttpClient, provideHttpClient, withXsrfConfiguration } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, describe, expect, it } from 'vitest';

import { xsrfConfiguration } from './xsrf-configuration';

describe('xsrfConfiguration', () => {
  afterEach(() => {
    document.cookie = 'XSRF-TOKEN=; Max-Age=0; Path=/';
  });

  function setUp(): { http: HttpClient; controller: HttpTestingController } {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withXsrfConfiguration(xsrfConfiguration)),
        provideHttpClientTesting(),
      ],
    });
    return {
      http: TestBed.inject(HttpClient),
      controller: TestBed.inject(HttpTestingController),
    };
  }

  it('sends X-XSRF-TOKEN from the XSRF-TOKEN cookie on a POST', () => {
    document.cookie = 'XSRF-TOKEN=token-123; Path=/';
    const { http, controller } = setUp();

    http.post('/api/invitations/exchange', {}).subscribe();

    const request = controller.expectOne('/api/invitations/exchange');
    expect(request.request.headers.get('X-XSRF-TOKEN')).toBe('token-123');
    controller.verify();
  });

  it('does not send the header on a GET', () => {
    document.cookie = 'XSRF-TOKEN=token-123; Path=/';
    const { http, controller } = setUp();

    http.get('/api/localization').subscribe();

    const request = controller.expectOne('/api/localization');
    expect(request.request.headers.has('X-XSRF-TOKEN')).toBe(false);
    controller.verify();
  });
});
