import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
  TestRequest,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatSnackBar } from '@angular/material/snack-bar';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { Appearance } from '../appearance/appearance';
import { AccountAppearance } from './account-appearance';

describe('AccountAppearance', () => {
  const open = vi.fn();
  let controller: HttpTestingController;
  let service: AccountAppearance;
  let appearance: Appearance;

  beforeEach(() => {
    localStorage.clear();
    open.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MatSnackBar, useValue: { open } },
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    service = TestBed.inject(AccountAppearance);
    appearance = TestBed.inject(Appearance);
  });

  async function nextRequest(): Promise<TestRequest> {
    await Promise.resolve();

    return controller.expectOne('/api/account/appearance');
  }

  afterEach(() => {
    controller.verify();
  });

  it('saves the choice on the account', async () => {
    appearance.select('Dark');
    const saving = service.save('Dark', 'System');
    const request = await nextRequest();
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ appearance: 'Dark' });
    expect(await saving).toBe(true);
    expect(appearance.choice()).toBe('Dark');
    expect(open).not.toHaveBeenCalled();
  });

  it('restores the previous choice and says so when saving fails', async () => {
    appearance.select('Light');
    const saving = service.save('Light', 'System');
    (await nextRequest()).flush(null, { status: 500, statusText: 'Server Error' });

    expect(await saving).toBe(false);
    expect(appearance.choice()).toBe('System');
    expect(open).toHaveBeenCalledExactlyOnceWith('Something went wrong. Try again.', 'Dismiss');
  });

  it('sends the saves one after the other', async () => {
    appearance.select('Light');
    const first = service.save('Light', 'System');
    appearance.select('Dark');
    const second = service.save('Dark', 'Light');

    const firstRequest = await nextRequest();
    controller.expectNone('/api/account/appearance');
    firstRequest.flush(null, { status: 204, statusText: 'No Content' });
    await first;

    const secondRequest = await nextRequest();
    secondRequest.flush(null, { status: 204, statusText: 'No Content' });

    expect(firstRequest.request.body).toEqual({ appearance: 'Light' });
    expect(secondRequest.request.body).toEqual({ appearance: 'Dark' });
    expect(await second).toBe(true);
  });

  it('keeps a newer choice when an older save fails, and restores the last saved one otherwise', async () => {
    appearance.select('Light');
    const first = service.save('Light', 'System');
    appearance.select('Dark');
    const second = service.save('Dark', 'Light');

    (await nextRequest()).flush(null, { status: 500, statusText: 'Server Error' });
    await first;

    expect(appearance.choice()).toBe('Dark');

    (await nextRequest()).flush(null, { status: 500, statusText: 'Server Error' });
    await second;

    expect(appearance.choice()).toBe('System');
  });
});
