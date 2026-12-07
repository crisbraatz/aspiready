import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { AntiforgeryToken } from './antiforgery-token';

describe('AntiforgeryToken', () => {
  function setUp(): { token: AntiforgeryToken; controller: HttpTestingController } {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    return {
      token: TestBed.inject(AntiforgeryToken),
      controller: TestBed.inject(HttpTestingController),
    };
  }

  it('asks for the token once and shares the answer', async () => {
    const { token, controller } = setUp();

    const first = token.ensure();
    const second = token.ensure();
    controller.expectOne('/api/antiforgery/token').flush(null);
    await Promise.all([first, second]);
    await token.ensure();

    expect(controller.match('/api/antiforgery/token')).toHaveLength(0);
  });

  it('asks again after a failure', async () => {
    const { token, controller } = setUp();

    const failed = token.ensure();
    controller
      .expectOne('/api/antiforgery/token')
      .flush(null, { status: 500, statusText: 'Error' });
    await expect(failed).rejects.toBeDefined();
    const retried = token.ensure();
    controller.expectOne('/api/antiforgery/token').flush(null);

    await expect(retried).resolves.toBeUndefined();
  });

  it('asks again after it was forgotten', async () => {
    const { token, controller } = setUp();
    const first = token.ensure();
    controller.expectOne('/api/antiforgery/token').flush(null);
    await first;

    token.forget();
    const second = token.ensure();
    controller.expectOne('/api/antiforgery/token').flush(null);

    await expect(second).resolves.toBeUndefined();
  });
});
