import { Clipboard } from '@angular/cdk/clipboard';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatMenuHarness } from '@angular/material/menu/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { PlatformOrganizationResponse } from '../../../../api/generated/model';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { CancelInvitationDialog } from '../cancel-invitation-dialog/cancel-invitation-dialog';
import { ChangeResponsibleDialog } from '../change-responsible-dialog/change-responsible-dialog';
import { CreateOrganizationDialog } from '../create-organization-dialog/create-organization-dialog';
import { InvitationOutcome, PlatformLoad, PlatformOrganizations } from '../platform-organizations';
import { PlatformOrganizationsPage } from './platform-organizations-page';

function organization(
  overrides: Partial<PlatformOrganizationResponse>,
): PlatformOrganizationResponse {
  return {
    organizationId: 'a',
    name: 'Acme Ltd',
    status: 'needsConfiguration',
    responsibleEmail: 'ana@acme.test',
    invitationManageable: true,
    databaseName: 'org_0193a1f0000070008000000000000001',
    logoVersion: null,
    createdAt: '2026-12-07T10:00:00Z',
    ...overrides,
  };
}

function loaded(
  items: readonly PlatformOrganizationResponse[],
  options: { page?: number; total?: number; allowMultiple?: boolean } = {},
): PlatformLoad {
  return {
    kind: 'loaded',
    page: {
      items,
      page: options.page ?? 1,
      total: options.total ?? items.length,
      allowMultiple: options.allowMultiple ?? true,
    },
  };
}

describe('PlatformOrganizationsPage', () => {
  const list = vi.fn<(page: number) => Promise<PlatformLoad>>();
  const resend = vi.fn<(id: string) => Promise<InvitationOutcome>>();
  const copy = vi.fn<(text: string) => boolean>();

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  async function render(first: PlatformLoad): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    fixture: ComponentFixture<PlatformOrganizationsPage>;
    open: ReturnType<typeof vi.fn>;
  }> {
    list.mockResolvedValue(first);
    copy.mockReturnValue(true);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: PlatformOrganizations, useValue: { list, resend } },
        { provide: Clipboard, useValue: { copy } },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage: vi.fn() } },
      ],
    });
    const open = vi.spyOn(TestBed.inject(MatDialog), 'open') as unknown as ReturnType<typeof vi.fn>;
    open.mockReturnValue({ afterClosed: () => of(false) });
    const fixture = TestBed.createComponent(PlatformOrganizationsPage);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      fixture,
      open,
    };
  }

  function rowsOf(element: HTMLElement): HTMLElement[] {
    return Array.from(element.querySelectorAll<HTMLElement>('[role="row"]')).slice(1);
  }

  it('marks the page as platform administration', async () => {
    const { element } = await render(loaded([organization({})]));

    expect(element.textContent).toContain('Platform admin');
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Organizations');
    expect(element.querySelector('.bg-secondary.h-0\\.5')).not.toBeNull();
  });

  it('shows the shared platform navigation with Organizations as the current page', async () => {
    const { element } = await render(loaded([organization({})]));
    const current = element.querySelector('app-platform-header nav a[aria-current="page"]');

    expect(current?.textContent.trim()).toBe('Organizations');
    expect(
      element.querySelector('app-platform-header nav a[href="/platform/accounts"]'),
    ).not.toBeNull();
  });

  it('links each organization name to its detail', async () => {
    const { element } = await render(
      loaded([organization({}), organization({ organizationId: 'b', name: null })]),
    );
    const links = rowsOf(element).map((row) => [
      row.querySelector('a')?.textContent.trim(),
      row.querySelector('a')?.getAttribute('href'),
    ]);

    expect(links).toEqual([
      ['Acme Ltd', '/platform/organizations/a'],
      ['Not named yet', '/platform/organizations/b'],
    ]);
  });

  it('lists name, status, responsible e-mail, creation date and database name', async () => {
    const { element } = await render(
      loaded([
        organization({}),
        organization({
          organizationId: 'b',
          name: null,
          status: 'active',
          responsibleEmail: null,
          invitationManageable: false,
        }),
      ]),
    );

    const [first, second] = rowsOf(element);
    expect(first.textContent).toContain('Acme Ltd');
    expect(first.textContent).toContain('Needs configuration');
    expect(first.textContent).toContain('ana@acme.test');
    expect(first.querySelector('time')?.getAttribute('datetime')).toBe('2026-12-07T10:00:00Z');
    expect(first.querySelector('.font-mono')?.textContent).toContain(
      'org_0193a1f0000070008000000000000001',
    );
    expect(second.textContent).toContain('Not named yet');
    expect(second.textContent).toContain('Active');
    expect(second.textContent).not.toContain('Manage');
  });

  it('shows a preparing row with the indeterminate bar', async () => {
    const { element } = await render(
      loaded([organization({ status: 'preparing', invitationManageable: false })]),
    );

    expect(rowsOf(element)[0].textContent).toContain('Preparing');
    expect(rowsOf(element)[0].querySelector('mat-progress-bar')).not.toBeNull();
  });

  it('refreshes every five seconds while a row is preparing', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    await render(loaded([organization({ status: 'preparing' })]));
    list.mockClear();

    await vi.advanceTimersByTimeAsync(5000);

    expect(list).toHaveBeenCalledTimes(1);
  });

  it('does not refresh when nothing is preparing', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    await render(loaded([organization({})]));
    list.mockClear();

    await vi.advanceTimersByTimeAsync(15000);

    expect(list).not.toHaveBeenCalled();
  });

  it('does not refresh while the page is hidden', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');
    await render(loaded([organization({ status: 'preparing' })]));
    list.mockClear();

    await vi.advanceTimersByTimeAsync(15000);

    expect(list).not.toHaveBeenCalled();
  });

  it('copies the database name and confirms it in a status region', async () => {
    const { loader, element } = await render(loaded([organization({})]));

    await (
      await loader.getHarness(
        MatButtonHarness.with({ selector: '[aria-label^="Copy database name of"]' }),
      )
    ).click();

    expect(copy).toHaveBeenCalledExactlyOnceWith('org_0193a1f0000070008000000000000001');
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Database name copied.',
    );
  });

  it('re-announces the confirmation when the database name is copied twice', async () => {
    const { loader, element, fixture } = await render(loaded([organization({})]));
    const button = await loader.getHarness(
      MatButtonHarness.with({ selector: '[aria-label^="Copy database name of"]' }),
    );

    await button.click();
    const first = element.querySelector('[role="status"] p');
    await button.click();
    await fixture.whenStable();

    expect(element.querySelector('[role="status"] p')?.textContent.trim()).toBe(
      'Database name copied.',
    );
    expect(element.querySelector('[role="status"] p')).not.toBe(first);
  });

  it('shows the full database name with a title and a labelled copy button', async () => {
    const { element } = await render(loaded([organization({})]));
    const [first] = rowsOf(element);

    expect(first.querySelector('.truncate')?.getAttribute('title')).toBe(
      'org_0193a1f0000070008000000000000001',
    );
    expect(first.querySelector('.truncate')?.textContent).toBe(
      'org_0193a1f0000070008000000000000001',
    );
    expect(
      first.querySelector('button[aria-label^="Copy database name of Acme Ltd"]'),
    ).not.toBeNull();
  });

  it('shows the suspended status and labels the preparing bar with the organization', async () => {
    const { element } = await render(
      loaded([
        organization({ organizationId: 'a', status: 'suspended', invitationManageable: false }),
        organization({ organizationId: 'b', name: 'Beta Co', status: 'preparing' }),
      ]),
    );
    const [suspended, preparing] = rowsOf(element);

    expect(suspended.textContent).toContain('Suspended');
    expect(preparing.querySelector('mat-progress-bar')?.getAttribute('aria-label')).toBe(
      'Preparing the database of Beta Co',
    );
  });

  it('announces the page number in a polite status region', async () => {
    const { element } = await render(loaded([organization({})], { total: 120 }));

    expect(element.querySelector('nav [role="status"]')?.textContent.trim()).toBe('Page 1');
  });

  it('keeps the e-mail address in one piece with break points after @ and dots', async () => {
    const { element } = await render(loaded([organization({})]));
    const [first] = rowsOf(element);

    expect(first.querySelectorAll('wbr')).toHaveLength(3);
    expect(first.textContent).toContain('ana@acme.test');
  });

  it('enables creation when the installation allows several organizations', async () => {
    const { loader, element } = await render(loaded([organization({})]));

    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Create organization' }));

    expect(await button.isDisabled()).toBe(false);
    expect(element.querySelector('#platform-create-note')).toBeNull();
    expect(element.querySelector('[aria-describedby="platform-create-note"]')).toBeNull();
  });

  it('disables creation with an explanation when only one organization is allowed', async () => {
    const { loader, element, open } = await render(
      loaded([organization({})], { allowMultiple: false }),
    );

    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Create organization' }));
    await button.click();

    expect(await button.isDisabled()).toBe(true);
    expect(element.querySelector('[aria-describedby="platform-create-note"]')).not.toBeNull();
    expect(element.querySelector('#platform-create-note')?.textContent).toContain(
      'This installation runs a single organization',
    );
    expect(open).not.toHaveBeenCalled();
  });

  it('opens the create dialog and reloads with a message once created', async () => {
    const { loader, element, open } = await render(loaded([organization({})]));
    open.mockReturnValue({ afterClosed: () => of(true) });
    list.mockClear();

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Create organization' }))).click();

    expect(open).toHaveBeenCalledWith(CreateOrganizationDialog, expect.anything());
    expect(list).toHaveBeenCalledWith(1);
    expect(element.querySelector('[role="status"]')?.textContent).toContain(
      'Organization created.',
    );
  });

  it('pages through the organizations 20 at a time', async () => {
    const { loader } = await render(loaded([organization({})], { page: 1, total: 120 }));
    const previous = await loader.getHarness(MatButtonHarness.with({ text: 'Previous' }));
    const next = await loader.getHarness(MatButtonHarness.with({ text: 'Next' }));

    expect(await previous.isDisabled()).toBe(true);
    expect(await next.isDisabled()).toBe(false);

    list.mockResolvedValue(loaded([organization({})], { page: 2, total: 120 }));
    await next.click();

    expect(list).toHaveBeenLastCalledWith(2);
    expect(await previous.isDisabled()).toBe(false);
  });

  describe('invitation menu', () => {
    async function openMenu(loader: HarnessLoader): Promise<MatMenuHarness> {
      const menu = await loader.getHarness(MatMenuHarness);
      await menu.open();

      return menu;
    }

    it('resends the invitation and confirms it', async () => {
      resend.mockResolvedValue({ kind: 'done' });
      const { loader, element } = await render(loaded([organization({})]));

      await (await openMenu(loader)).clickItem({ text: 'Resend invitation' });

      expect(resend).toHaveBeenCalledExactlyOnceWith('a');
      expect(element.querySelector('[role="status"]')?.textContent).toContain(
        'Invitation sent again.',
      );
    });

    it('shows the failure of a resend and reloads the list', async () => {
      resend.mockResolvedValue({ kind: 'failed', problemCode: 'invitation.notPending' });
      const { loader, element } = await render(loaded([organization({})]));
      list.mockClear();

      await (await openMenu(loader)).clickItem({ text: 'Resend invitation' });

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'This invitation can no longer be changed.',
      );
      expect(list).toHaveBeenCalled();
    });

    it('shows the rate limit notice when resending too often', async () => {
      resend.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 45 });
      const { loader, element } = await render(loaded([organization({})]));

      await (await openMenu(loader)).clickItem({ text: 'Resend invitation' });

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    });

    it('opens the change dialog with the organization and focuses the menu button after', async () => {
      const { loader, open, fixture } = await render(loaded([organization({})]));
      open.mockReturnValue({ afterClosed: () => of(true) });

      await (await openMenu(loader)).clickItem({ text: 'Change e-mail' });
      await fixture.whenStable();

      expect(open).toHaveBeenCalledWith(
        ChangeResponsibleDialog,
        expect.objectContaining({
          data: { organizationId: 'a', label: 'Acme Ltd', email: 'ana@acme.test' },
        }),
      );
      expect(document.activeElement?.id).toBe('manage-a');
      expect((fixture.nativeElement as HTMLElement).textContent).toContain(
        'Invitation sent to the new address.',
      );
    });

    it('opens the cancel dialog and confirms the cancellation', async () => {
      const { loader, open, element } = await render(loaded([organization({})]));
      open.mockReturnValue({ afterClosed: () => of(true) });

      await (await openMenu(loader)).clickItem({ text: 'Cancel invitation' });

      expect(open).toHaveBeenCalledWith(CancelInvitationDialog, expect.anything());
      expect(element.textContent).toContain('Invitation cancelled.');
    });

    it('offers no cancel action when no invitation is pending', async () => {
      const { loader } = await render(loaded([organization({ responsibleEmail: null })]));

      const menu = await openMenu(loader);

      expect(await menu.getItems({ text: 'Cancel invitation' })).toHaveLength(0);
      expect(await menu.getItems({ text: 'Resend invitation' })).toHaveLength(1);
    });
  });

  it('shows a message to accounts that are not platform administrators', async () => {
    const { element } = await render({ kind: 'forbidden' });

    expect(element.querySelector('h1')?.textContent.trim()).toBe("You can't open this page");
  });

  it('offers a retry when the list cannot be loaded', async () => {
    const { loader, element } = await render({ kind: 'failed' });

    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't load the organizations");
    list.mockResolvedValue(loaded([organization({})]));
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Try again' }))).click();

    expect(rowsOf(element)).toHaveLength(1);
  });

  it('says so when there are no organizations', async () => {
    const { element } = await render(loaded([]));

    expect(element.textContent).toContain('There are no organizations yet.');
  });
});
