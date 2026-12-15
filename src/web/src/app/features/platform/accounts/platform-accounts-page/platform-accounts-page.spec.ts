import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonToggleGroupHarness } from '@angular/material/button-toggle/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { PlatformAccountResponse } from '../../../../api/generated/model';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountStatusFilter, PlatformAccounts, PlatformAccountsLoad } from '../platform-accounts';
import { PlatformAccountsPage } from './platform-accounts-page';

function account(overrides: Partial<PlatformAccountResponse>): PlatformAccountResponse {
  return {
    accountId: 'a',
    name: 'Ana Beatriz',
    email: 'ana@example.test',
    status: 'active',
    createdAt: '2026-12-03T10:00:00Z',
    lastAccessAt: '2026-12-09T09:12:00Z',
    photoVersion: null,
    ...overrides,
  };
}

function loaded(
  items: readonly PlatformAccountResponse[],
  options: { page?: number; total?: number } = {},
): PlatformAccountsLoad {
  return {
    kind: 'loaded',
    page: { items, page: options.page ?? 1, total: options.total ?? items.length },
  };
}

describe('PlatformAccountsPage', () => {
  const list =
    vi.fn<
      (search: string, status: AccountStatusFilter, page: number) => Promise<PlatformAccountsLoad>
    >();

  afterEach(() => {
    vi.useRealTimers();
  });

  async function render(
    first: PlatformAccountsLoad,
    url = '/platform/accounts',
  ): Promise<{ element: HTMLElement; loader: HarnessLoader; harness: RouterTestingHarness }> {
    list.mockReset();
    list.mockResolvedValue(first);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'platform/accounts', component: PlatformAccountsPage }]),
        { provide: PlatformAccounts, useValue: { list } },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage: vi.fn() } },
      ],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    await harness.fixture.whenStable();

    return {
      element: harness.fixture.nativeElement as HTMLElement,
      loader: TestbedHarnessEnvironment.loader(harness.fixture),
      harness,
    };
  }

  function search(element: HTMLElement): HTMLInputElement {
    const input = element.querySelector<HTMLInputElement>('input[type="search"]');

    if (input === null) {
      throw new Error('The search field was not rendered');
    }

    return input;
  }

  function type(element: HTMLElement, text: string): void {
    const input = search(element);
    input.value = text;
    input.dispatchEvent(new Event('input'));
  }

  function url(): string {
    return TestBed.inject(Router).url;
  }

  it('lists the first page without filters', async () => {
    const { element } = await render(loaded([account({})]));

    expect(list).toHaveBeenCalledExactlyOnceWith('', 'all', 1);
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Accounts');
    expect(
      element.querySelector('app-platform-header nav a[aria-current="page"]')?.textContent,
    ).toBe('Accounts');
  });

  it('shows avatar, name, e-mail, status, created date and last access of each account', async () => {
    const { element } = await render(
      loaded([
        account({}),
        account({
          accountId: 'b',
          name: 'Carlos Silva',
          email: 'carlos@example.test',
          status: 'blocked',
          lastAccessAt: null,
        }),
      ]),
    );

    const [first, second] = Array.from(element.querySelectorAll('app-member-row'));

    expect(first.querySelector('app-avatar')?.textContent.trim()).toBe('AB');
    expect(first.textContent).toContain('Ana Beatriz');
    expect(first.textContent).toContain('ana@example.test');
    expect(first.querySelector('app-chip')?.textContent).toBe('Active');
    expect(first.querySelectorAll('time')[0].getAttribute('datetime')).toBe('2026-12-03T10:00:00Z');
    expect(first.querySelectorAll('time')[1].getAttribute('datetime')).toBe('2026-12-09T09:12:00Z');
    expect(first.querySelector('a')?.getAttribute('href')).toBe('/platform/accounts/a');
    expect(second.querySelector('app-chip')?.textContent).toBe('Blocked');
    expect(second.textContent).toContain('Never');
    expect(second.querySelectorAll('time')).toHaveLength(1);
  });

  it('shows the photo of an account in its row', async () => {
    const { element } = await render(loaded([account({ photoVersion: 'abc' })]));

    expect(element.querySelector('app-member-row app-avatar img')?.getAttribute('src')).toBe(
      '/api/accounts/a/photo?v=abc',
    );
  });

  it('shows the pager only with more than one page and asks for the next page in the URL', async () => {
    const one = await render(loaded([account({})]));

    expect(one.element.querySelector('app-pager nav')).toBeNull();

    TestBed.resetTestingModule();
    const many = await render(loaded([account({})], { total: 45 }));

    expect(many.element.querySelector('app-pager')?.textContent).toContain('Page 1 of 3');

    const next = Array.from(many.element.querySelectorAll('app-pager button')).find(
      (button) => button.textContent.trim() === 'Next',
    );
    next?.dispatchEvent(new Event('click'));
    await many.harness.fixture.whenStable();

    expect(url()).toBe('/platform/accounts?page=2');
    expect(list).toHaveBeenLastCalledWith('', 'all', 2);
  });

  it('limits the search to 100 characters', async () => {
    const { element } = await render(loaded([account({})]));

    expect(search(element).getAttribute('maxlength')).toBe('100');
  });

  it('searches after a pause, goes back to page 1 and keeps the search in the URL', async () => {
    const { element } = await render(
      loaded([account({})], { total: 45 }),
      '/platform/accounts?page=2',
    );
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    list.mockClear();

    type(element, 'ana');
    await vi.advanceTimersByTimeAsync(299);

    expect(list).not.toHaveBeenCalled();

    await vi.advanceTimersByTimeAsync(1);
    await vi.waitFor(() => {
      expect(list).toHaveBeenCalledExactlyOnceWith('ana', 'all', 1);
    });

    expect(url()).toBe('/platform/accounts?search=ana');
  });

  it('filters by status, goes back to page 1 and keeps the filter in the URL', async () => {
    const { loader, harness } = await render(
      loaded([account({})], { total: 45 }),
      '/platform/accounts?page=2',
    );
    const group = await loader.getHarness(MatButtonToggleGroupHarness);

    await (await group.getToggles({ text: 'Blocked' }))[0].check();
    await harness.fixture.whenStable();

    expect(url()).toBe('/platform/accounts?status=blocked');
    expect(list).toHaveBeenLastCalledWith('', 'blocked', 1);
  });

  it('restores the search, the filter and the page from the URL', async () => {
    const { element, loader } = await render(
      loaded([account({})], { page: 2, total: 45 }),
      '/platform/accounts?search=ana&status=blocked&page=2',
    );
    const group = await loader.getHarness(MatButtonToggleGroupHarness);
    const [checked] = await group.getToggles({ checked: true });

    expect(list).toHaveBeenCalledExactlyOnceWith('ana', 'blocked', 2);
    expect(search(element).value).toBe('ana');
    expect(await checked.getText()).toBe('Blocked');
  });

  it('explains an empty result and clears the filters', async () => {
    const { element, harness } = await render(
      loaded([]),
      '/platform/accounts?search=zzz&status=active',
    );

    expect(element.querySelector('[role="status"]')?.textContent).toContain(
      'No accounts match this search.',
    );

    const clear = Array.from(element.querySelectorAll('button')).find(
      (button) => button.textContent.trim() === 'Clear filters',
    );
    clear?.dispatchEvent(new Event('click'));
    await harness.fixture.whenStable();

    expect(url()).toBe('/platform/accounts');
    expect(list).toHaveBeenLastCalledWith('', 'all', 1);
    expect(search(element).value).toBe('');
  });

  it('offers no filter to clear when nothing is filtered', async () => {
    const { element } = await render(loaded([]));

    expect(element.textContent).toContain('No accounts match this search.');
    expect(element.textContent).not.toContain('Clear filters');
  });

  it('announces how many accounts were found', async () => {
    const { element } = await render(loaded([account({})], { total: 41 }));

    expect(element.querySelector('[role="status"].sr-only')?.textContent).toContain(
      '41 accounts found',
    );
  });

  it('shows the forbidden state with a way back to Security', async () => {
    const { element } = await render({ kind: 'forbidden' });

    expect(element.textContent).toContain("You can't open this page");
    expect(element.querySelector('a[href="/account/security"]')).not.toBeNull();
    expect(element.querySelector('app-member-row')).toBeNull();
  });

  it('shows an error state and retries', async () => {
    const { element, harness } = await render({ kind: 'failed' });

    expect(element.textContent).toContain("We can't load the accounts");

    list.mockResolvedValue(loaded([account({})]));
    const retry = Array.from(element.querySelectorAll('button')).find(
      (button) => button.textContent.trim() === 'Try again',
    );
    retry?.dispatchEvent(new Event('click'));
    await harness.fixture.whenStable();

    expect(element.querySelector('app-member-row')).not.toBeNull();
  });
});
