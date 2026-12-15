import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { Observable, of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';

import {
  PlatformAccountDetailResponse,
  PlatformAccountOrganizationResponse,
} from '../../../../api/generated/model';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountDialogResult } from '../account-dialog';
import { BlockAccountDialog } from '../block-account-dialog/block-account-dialog';
import { PlatformAdministratorDialog } from '../platform-administrator-dialog/platform-administrator-dialog';
import { PlatformDetailLoad } from '../../platform-detail-load';
import { PlatformPage } from '../../platform-page';
import { PlatformAccounts } from '../platform-accounts';
import { PlatformAccountDetailPage } from './platform-account-detail-page';

const detail: PlatformAccountDetailResponse = {
  accountId: 'a1',
  name: 'Ana Beatriz',
  email: 'ana@example.test',
  status: 'active',
  createdAt: '2026-12-03T10:00:00Z',
  lastAccessAt: '2026-12-09T09:12:00Z',
  isPlatformAdministrator: false,
  activeSessionCount: '2',
  isSelf: false,
  version: '5',
  photoVersion: null,
};

function organization(
  overrides: Partial<PlatformAccountOrganizationResponse> = {},
): PlatformAccountOrganizationResponse {
  return {
    organizationId: 'o1',
    name: 'Acme Ltd',
    logoVersion: null,
    role: 'administrator',
    membershipStatus: 'active',
    organizationStatus: 'active',
    ...overrides,
  };
}

function loadedAccount(
  overrides: Partial<PlatformAccountDetailResponse> = {},
): PlatformDetailLoad<PlatformAccountDetailResponse> {
  return { kind: 'loaded', value: { ...detail, ...overrides } };
}

function loadedOrganizations(
  items: readonly PlatformAccountOrganizationResponse[] = [organization()],
  options: { page?: number; total?: number } = {},
): PlatformDetailLoad<PlatformPage<PlatformAccountOrganizationResponse>> {
  return {
    kind: 'loaded',
    value: { items, page: options.page ?? 1, total: options.total ?? items.length },
  };
}

describe('PlatformAccountDetailPage', () => {
  async function render(
    account: readonly PlatformDetailLoad<PlatformAccountDetailResponse>[],
    organizations: readonly PlatformDetailLoad<
      PlatformPage<PlatformAccountOrganizationResponse>
    >[] = [loadedOrganizations()],
    dialogResult?: AccountDialogResult,
  ) {
    const accountQueue = [...account];
    const organizationQueue = [...organizations];
    const loadAccount = vi.fn(() =>
      Promise.resolve(accountQueue.shift() ?? { kind: 'failed' as const }),
    );
    const loadOrganizations = vi.fn<
      (
        accountId: string,
        page: number,
      ) => Promise<PlatformDetailLoad<PlatformPage<PlatformAccountOrganizationResponse>>>
    >(() => Promise.resolve(organizationQueue.shift() ?? { kind: 'failed' as const }));
    const open =
      vi.fn<(component: unknown, config: unknown) => { afterClosed: () => Observable<unknown> }>();
    open.mockReturnValue({ afterClosed: () => of(dialogResult) });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: new Map([['accountId', 'a1']]) } },
        },
        {
          provide: PlatformAccounts,
          useValue: { detail: loadAccount, organizations: loadOrganizations },
        },
        { provide: MatDialog, useValue: { open } },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(PlatformAccountDetailPage);
    await fixture.whenStable();

    return {
      fixture,
      element: fixture.nativeElement as HTMLElement,
      loadAccount,
      loadOrganizations,
      open,
    };
  }

  function actions(element: HTMLElement): HTMLButtonElement[] {
    return Array.from(element.querySelectorAll('[aria-labelledby="account-access-title"] button'));
  }

  function facts(element: HTMLElement): Map<string, string> {
    const cells = Array.from(element.querySelectorAll('dl > *')).map((cell) =>
      cell.textContent.trim(),
    );

    return new Map(
      Array.from({ length: cells.length / 2 }, (_, i) => [cells[2 * i], cells[2 * i + 1]]),
    );
  }

  it('shows every fact of the account', async () => {
    const { element } = await render([loadedAccount()]);

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Ana Beatriz');
    expect(element.querySelector('app-avatar')?.textContent.trim()).toBe('AB');
    expect(element.textContent).toContain('ana@example.test');
    expect(Array.from(facts(element).keys())).toEqual([
      'Status',
      'Created',
      'Last access',
      'Active sessions',
    ]);
    expect(facts(element).get('Status')).toBe('Active');
    expect(facts(element).get('Active sessions')).toBe('2');
    expect(element.querySelectorAll('dl time')[0].getAttribute('datetime')).toBe(
      '2026-12-03T10:00:00Z',
    );
    expect(element.querySelectorAll('dl time')[1].getAttribute('datetime')).toBe(
      '2026-12-09T09:12:00Z',
    );
  });

  it('shows the photo of the account when there is one', async () => {
    const { element } = await render([loadedAccount({ photoVersion: 'abc' })]);

    expect(element.querySelector('app-avatar img')?.getAttribute('src')).toBe(
      '/api/accounts/a1/photo?v=abc',
    );
  });

  it('says Never when the account was never used', async () => {
    const { element } = await render([loadedAccount({ lastAccessAt: null })]);

    expect(facts(element).get('Last access')).toBe('Never');
  });

  it('shows the Platform administrator chip only for platform administrators', async () => {
    const administrator = await render([loadedAccount({ isPlatformAdministrator: true })]);

    expect(administrator.element.querySelector('app-chip.border-secondary')?.textContent).toBe(
      'Platform administrator',
    );

    TestBed.resetTestingModule();
    const other = await render([loadedAccount()]);

    expect(other.element.textContent).not.toContain('Platform administrator');
  });

  it('shows a blocked account with the Unblock action', async () => {
    const { element } = await render([loadedAccount({ status: 'blocked' })]);

    expect(element.querySelector('dl app-chip')?.textContent).toBe('Blocked');
    expect(actions(element).map((button) => button.textContent.trim())).toEqual([
      'Unblock account',
      'Make platform administrator',
    ]);
  });

  it('lists the organizations with role, membership and organization status', async () => {
    const { element } = await render(
      [loadedAccount()],
      [
        loadedOrganizations([
          organization(),
          organization({
            organizationId: 'o2',
            name: null,
            role: 'member',
            membershipStatus: 'blocked',
            organizationStatus: 'suspended',
          }),
        ]),
      ],
    );
    const [first, second] = Array.from(
      element.querySelectorAll('[aria-labelledby="account-organizations-title"] li a'),
    );
    const chips = (row: Element) =>
      Array.from(row.querySelectorAll('app-chip')).map((chip) =>
        chip.textContent.replace(/\s+/gu, ' ').trim(),
      );

    expect(first.getAttribute('href')).toBe('/platform/organizations/o1');
    expect(first.textContent).toContain('Acme Ltd');
    expect(chips(first)).toEqual([
      'Role: Administrator',
      'Membership: Active',
      'Organization: Active',
    ]);
    expect(second.getAttribute('href')).toBe('/platform/organizations/o2');
    expect(second.textContent).toContain('Not named yet');
    expect(chips(second)).toEqual([
      'Role: Member',
      'Membership: Blocked',
      'Organization: Suspended',
    ]);
  });

  it('says when the account belongs to no organization', async () => {
    const { element } = await render([loadedAccount()], [loadedOrganizations([])]);

    expect(element.textContent).toContain("This account doesn't belong to any organization.");
  });

  it('pages the organizations and hides the pager with one page', async () => {
    const single = await render([loadedAccount()]);

    expect(single.element.querySelector('app-pager nav')).toBeNull();

    TestBed.resetTestingModule();
    const many = await render(
      [loadedAccount()],
      [
        loadedOrganizations([organization()], { total: 45 }),
        loadedOrganizations([organization()], { page: 2, total: 45 }),
      ],
    );

    expect(many.element.querySelector('app-pager')?.textContent).toContain('Page 1 of 3');

    const next = Array.from(many.element.querySelectorAll('app-pager button')).find(
      (button) => button.textContent.trim() === 'Next',
    );
    next?.dispatchEvent(new Event('click'));
    await many.fixture.whenStable();

    expect(many.loadOrganizations).toHaveBeenLastCalledWith('a1', 2);
    expect(many.element.querySelector('app-pager')?.textContent).toContain('Page 2 of 3');
  });

  it('offers to remove the platform administrator role from a platform administrator', async () => {
    const { element } = await render([loadedAccount({ isPlatformAdministrator: true })]);

    expect(actions(element).map((button) => button.textContent.trim())).toEqual([
      'Block account',
      'Remove platform administrator',
    ]);
  });

  it('offers Block account on an active account', async () => {
    const { element } = await render([loadedAccount()]);

    expect(actions(element).map((button) => button.textContent.trim())).toEqual([
      'Block account',
      'Make platform administrator',
    ]);
    expect(actions(element)[0].getAttribute('aria-disabled')).toBeNull();
  });

  it('disables the action on the own account and says why', async () => {
    const { element } = await render([loadedAccount({ isSelf: true })]);
    const reason = element.querySelector('#account-self-reason');

    expect(reason?.textContent.trim()).toBe("You can't change your own account.");

    for (const button of actions(element)) {
      expect(button.getAttribute('aria-disabled')).toBe('true');
      expect(button.getAttribute('aria-describedby')).toBe('account-self-reason');
    }
  });

  it('keeps the same button, so focus stays, when Block turns into Unblock', async () => {
    const { element, fixture } = await render([loadedAccount()], undefined, {
      kind: 'changed',
      account: { ...detail, status: 'blocked', version: '6' },
    });
    const before = actions(element)[0];

    before.click();
    await fixture.whenStable();

    expect(actions(element)[0]).toBe(before);
  });

  it('shows an inline failure and keeps the page when changing the organizations page fails', async () => {
    const { element, fixture } = await render(
      [loadedAccount()],
      [loadedOrganizations([organization()], { total: 45 })],
    );
    const next = Array.from(element.querySelectorAll('app-pager button')).find(
      (button) => button.textContent.trim() === 'Next',
    );

    next?.dispatchEvent(new Event('click'));
    await fixture.whenStable();

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Something went wrong. Try again.',
    );
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Ana Beatriz');
  });

  it('opens the block dialog with the loaded account and shows the blocked account', async () => {
    const { element, open, fixture } = await render([loadedAccount()], undefined, {
      kind: 'changed',
      account: { ...detail, status: 'blocked', version: '6' },
    });

    actions(element)[0].click();
    await fixture.whenStable();

    expect(open.mock.calls[0][0]).toBe(BlockAccountDialog);
    expect(open.mock.calls[0][1]).toMatchObject({ data: { account: { version: '5' } } });
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Account blocked. Every session ended.',
    );
    expect(element.querySelector('dl app-chip')?.textContent).toBe('Blocked');
    expect(actions(element)[0].textContent.trim()).toBe('Unblock account');
  });

  it('opens the platform administrator dialog with the loaded account and shows the chip', async () => {
    const { element, open, fixture } = await render([loadedAccount()], undefined, {
      kind: 'changed',
      account: { ...detail, isPlatformAdministrator: true, version: '6' },
    });

    actions(element)[1].click();
    await fixture.whenStable();

    expect(open.mock.calls[0][0]).toBe(PlatformAdministratorDialog);
    expect(open.mock.calls[0][1]).toMatchObject({ data: { account: { version: '5' } } });
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Platform administrator added.',
    );
    expect(element.querySelector('app-chip.border-secondary')?.textContent).toBe(
      'Platform administrator',
    );
    expect(actions(element)[1].textContent.trim()).toBe('Remove platform administrator');
  });

  it('announces the removal of the platform administrator role', async () => {
    const { element, fixture } = await render(
      [loadedAccount({ isPlatformAdministrator: true })],
      undefined,
      { kind: 'changed', account: { ...detail, isPlatformAdministrator: false, version: '6' } },
    );

    actions(element)[1].click();
    await fixture.whenStable();

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Platform administrator removed.',
    );
    expect(element.querySelector('app-chip.border-secondary')).toBeNull();
  });

  it('reloads the account and says so after a stale platform administrator change', async () => {
    const { element, loadAccount, fixture } = await render(
      [loadedAccount(), loadedAccount({ isPlatformAdministrator: true, version: '9' })],
      [loadedOrganizations(), loadedOrganizations()],
      { kind: 'stale' },
    );

    actions(element)[1].click();
    await fixture.whenStable();

    expect(loadAccount).toHaveBeenCalledTimes(2);
    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Someone else changed this account. We loaded the latest version. Review it and try again.',
    );
    expect(element.querySelector('app-chip.border-secondary')).not.toBeNull();
  });

  it('announces an unblock', async () => {
    const { element, fixture } = await render([loadedAccount({ status: 'blocked' })], undefined, {
      kind: 'changed',
      account: { ...detail, status: 'active', version: '6' },
    });

    actions(element)[0].click();
    await fixture.whenStable();

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Account unblocked.');
    expect(actions(element)[0].textContent.trim()).toBe('Block account');
  });

  it('keeps everything as it was when the dialog is dismissed', async () => {
    const { element, fixture } = await render([loadedAccount()]);

    actions(element)[0].click();
    await fixture.whenStable();

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('');
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('reloads the account and says so after a stale version', async () => {
    const { element, loadAccount, fixture } = await render(
      [loadedAccount(), loadedAccount({ status: 'blocked', version: '9' })],
      [loadedOrganizations(), loadedOrganizations()],
      { kind: 'stale' },
    );

    actions(element)[0].click();
    await fixture.whenStable();

    expect(loadAccount).toHaveBeenCalledTimes(2);
    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Someone else changed this account. We loaded the latest version. Review it and try again.',
    );
    expect(element.querySelector('dl app-chip')?.textContent).toBe('Blocked');
  });

  it('switches to the forbidden state when the caller is no longer a platform administrator', async () => {
    const { element, fixture } = await render([loadedAccount()], undefined, { kind: 'forbidden' });

    actions(element)[0].click();
    await fixture.whenStable();

    expect(element.querySelector('h1')?.textContent.trim()).toBe("You can't open this page");
  });

  it('switches to the not found state when the account is gone', async () => {
    const { element, fixture } = await render([loadedAccount()], undefined, { kind: 'notFound' });

    actions(element)[0].click();
    await fixture.whenStable();

    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't find this account");
  });

  it('shows the forbidden state with a way back to Security', async () => {
    const { element } = await render([{ kind: 'forbidden' }], [{ kind: 'forbidden' }]);

    expect(element.querySelector('h1')?.textContent.trim()).toBe("You can't open this page");
    expect(element.querySelector('a[href="/account/security"]')).not.toBeNull();
  });

  it('says when the account cannot be found and links back to the list', async () => {
    const { element } = await render([{ kind: 'notFound' }], [{ kind: 'notFound' }]);

    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't find this account");
    expect(element.querySelector('a[href="/platform/accounts"]')?.textContent.trim()).toBe(
      'Back to accounts',
    );
  });

  it('offers to try again after a failure', async () => {
    const { element, loadAccount, fixture } = await render(
      [{ kind: 'failed' }, loadedAccount()],
      [{ kind: 'failed' }, loadedOrganizations()],
    );

    element.querySelector('button')?.click();
    await fixture.whenStable();

    expect(loadAccount).toHaveBeenCalledTimes(2);
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Ana Beatriz');
  });

  it('shows the status once and keeps the administrator chip in the header', async () => {
    const { element } = await render([
      loadedAccount({ status: 'blocked', isPlatformAdministrator: true }),
    ]);

    expect(element.querySelectorAll('dl app-chip')).toHaveLength(1);
    expect(
      Array.from(element.querySelectorAll('app-platform-header app-chip')).map(
        (chip) => chip.textContent,
      ),
    ).toEqual(['Platform administrator']);
  });

  it('keeps the way back to the list above the title, apart from the actions', async () => {
    const { element } = await render([loadedAccount()]);

    expect(
      element.querySelector('app-platform-header a[platformBack][href="/platform/accounts"]'),
    ).not.toBeNull();
    expect(element.querySelector('[aria-labelledby="account-access-title"] a')).toBeNull();
  });

  it('keeps a very long name and e-mail inside the page', async () => {
    const { element } = await render([
      loadedAccount({ name: 'Maximiliano '.repeat(15), email: `${'x'.repeat(120)}@example.test` }),
    ]);

    expect(element.querySelector('h1')?.className).toContain('break-words');
    expect(element.querySelector('h1 + p')?.className).toContain('break-words');
  });

  it('lets the e-mail break after its separators', async () => {
    const { element } = await render([loadedAccount({ email: 'maria.souza@example.test' })]);

    expect(element.querySelectorAll('h1 + p wbr').length).toBeGreaterThan(1);
  });
});
