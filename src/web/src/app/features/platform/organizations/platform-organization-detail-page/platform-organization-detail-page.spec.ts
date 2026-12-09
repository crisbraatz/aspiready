import { Clipboard } from '@angular/cdk/clipboard';
import { signal } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';

import {
  PlatformOrganizationDetailResponse,
  PlatformOrganizationInvitationResponse,
  PlatformOrganizationMemberResponse,
} from '../../../../api/generated/model';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { OrganizationSuspensionDialogResult } from '../organization-dialog';
import { PlatformDetailLoad } from '../../platform-detail-load';
import { PlatformPage } from '../../platform-page';
import { PlatformOrganizations } from '../platform-organizations';
import { PlatformOrganizationDetailPage } from './platform-organization-detail-page';

const detail: PlatformOrganizationDetailResponse = {
  organizationId: 'o1',
  name: 'Acme Ltd',
  status: 'active',
  responsibleEmail: null,
  invitationManageable: false,
  databaseName: 'org_0193a1f0000070008000000000000001',
  logoVersion: null,
  createdAt: '2026-12-01T10:00:00Z',
  version: '3',
};

function member(
  overrides: Partial<PlatformOrganizationMemberResponse> = {},
): PlatformOrganizationMemberResponse {
  return {
    accountId: 'a1',
    name: 'Ana Beatriz',
    email: 'ana@acme.test',
    role: 'administrator',
    status: 'active',
    ...overrides,
  };
}

function invitation(
  overrides: Partial<PlatformOrganizationInvitationResponse> = {},
): PlatformOrganizationInvitationResponse {
  return {
    invitationId: 'i1',
    email: 'new@acme.test',
    role: 'member',
    sentAt: '2026-12-07T10:00:00Z',
    expiresAt: '2026-12-14T10:00:00Z',
    expired: false,
    ...overrides,
  };
}

function loadedDetail(
  overrides: Partial<PlatformOrganizationDetailResponse> = {},
): PlatformDetailLoad<PlatformOrganizationDetailResponse> {
  return { kind: 'loaded', value: { ...detail, ...overrides } };
}

function loadedMembers(
  items: readonly PlatformOrganizationMemberResponse[] = [member()],
  options: { page?: number; total?: number } = {},
): PlatformDetailLoad<PlatformPage<PlatformOrganizationMemberResponse>> {
  return {
    kind: 'loaded',
    value: { items, page: options.page ?? 1, total: options.total ?? items.length },
  };
}

function loadedInvitations(
  items: readonly PlatformOrganizationInvitationResponse[] = [],
  options: { page?: number; total?: number } = {},
): PlatformDetailLoad<PlatformPage<PlatformOrganizationInvitationResponse>> {
  return {
    kind: 'loaded',
    value: { items, page: options.page ?? 1, total: options.total ?? items.length },
  };
}

describe('PlatformOrganizationDetailPage', () => {
  async function render(
    options: {
      detail?: PlatformDetailLoad<PlatformOrganizationDetailResponse>[];
      members?: PlatformDetailLoad<PlatformPage<PlatformOrganizationMemberResponse>>[];
      invitations?: PlatformDetailLoad<PlatformPage<PlatformOrganizationInvitationResponse>>[];
      dialogResult?: OrganizationSuspensionDialogResult;
    } = {},
  ) {
    const detailQueue = [...(options.detail ?? [loadedDetail()])];
    const membersQueue = [...(options.members ?? [loadedMembers()])];
    const invitationsQueue = [...(options.invitations ?? [loadedInvitations()])];
    const loadDetail = vi.fn(() =>
      Promise.resolve(detailQueue.shift() ?? { kind: 'failed' as const }),
    );
    const loadMembers = vi.fn<
      (
        id: string,
        page: number,
      ) => Promise<PlatformDetailLoad<PlatformPage<PlatformOrganizationMemberResponse>>>
    >(() => Promise.resolve(membersQueue.shift() ?? { kind: 'failed' as const }));
    const loadInvitations = vi.fn<
      (
        id: string,
        page: number,
      ) => Promise<PlatformDetailLoad<PlatformPage<PlatformOrganizationInvitationResponse>>>
    >(() => Promise.resolve(invitationsQueue.shift() ?? { kind: 'failed' as const }));
    const copy = vi.fn<(text: string) => boolean>(() => true);
    const open = vi.fn(() => ({ afterClosed: () => of(options.dialogResult) }));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: new Map([['organizationId', 'o1']]) } },
        },
        {
          provide: PlatformOrganizations,
          useValue: { detail: loadDetail, members: loadMembers, invitations: loadInvitations },
        },
        { provide: Clipboard, useValue: { copy } },
        { provide: MatDialog, useValue: { open } },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(PlatformOrganizationDetailPage);
    await fixture.whenStable();

    return {
      fixture,
      element: fixture.nativeElement as HTMLElement,
      loadDetail,
      loadMembers,
      loadInvitations,
      copy,
      open,
    };
  }

  function facts(element: HTMLElement): Map<string, string> {
    const cells = Array.from(element.querySelectorAll('dl > *')).map((cell) =>
      cell.textContent.trim(),
    );

    return new Map(
      Array.from({ length: cells.length / 2 }, (_, i) => [cells[2 * i], cells[2 * i + 1]]),
    );
  }

  function section(element: HTMLElement, titleId: string): HTMLElement {
    const found = element.querySelector<HTMLElement>(`[aria-labelledby="${titleId}"]`);

    if (found === null) {
      throw new Error(`Section ${titleId} was not rendered`);
    }

    return found;
  }

  it('shows the logo, the name, the status and the facts', async () => {
    const { element } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Acme Ltd');
    expect(element.querySelector('app-organization-logo')?.textContent.trim()).toBe('AL');
    expect(element.querySelector('app-platform-header app-chip')?.textContent).toBe('Active');
    expect(Array.from(facts(element).keys())).toEqual(['Created', 'Database', 'Responsible']);
    expect(element.querySelector('dl time')?.getAttribute('datetime')).toBe('2026-12-01T10:00:00Z');
    expect(element.querySelector('.font-mono')?.textContent).toBe(
      'org_0193a1f0000070008000000000000001',
    );
  });

  it('says Not named yet when the organization has no name', async () => {
    const { element } = await render({ detail: [loadedDetail({ name: null })] });

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Not named yet');
  });

  it.each([
    ['needsConfiguration', 'Needs configuration'],
    ['preparing', 'Preparing'],
    ['suspended', 'Suspended'],
  ])('shows the %s status', async (status, text) => {
    const { element } = await render({ detail: [loadedDetail({ status })] });

    expect(element.querySelector('app-platform-header app-chip')?.textContent).toBe(text);
  });

  it('copies the database name and announces it', async () => {
    const { element, fixture, copy } = await render();

    element.querySelector<HTMLButtonElement>('dl button')?.click();
    await fixture.whenStable();

    expect(copy).toHaveBeenCalledWith('org_0193a1f0000070008000000000000001');
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Database name copied.',
    );
    expect(element.querySelector('dl button')?.getAttribute('aria-label')).toBe(
      'Copy database name',
    );
  });

  it.each([
    [{ responsibleEmail: 'x@y.test', invitationManageable: true }, 'Pending: x@y.test'],
    [{ responsibleEmail: null, invitationManageable: true }, 'Expired or cancelled'],
    [{ status: 'active' }, 'Accepted'],
    [{ status: 'suspended' }, 'Accepted'],
    [{ status: 'preparing' }, 'None'],
  ])('shows the responsible invitation for %j as %s', async (overrides, text) => {
    const { element } = await render({ detail: [loadedDetail(overrides)] });

    expect(facts(element).get('Responsible')).toBe(text);
  });

  it('lists the members with role, Blocked chip and a link to the account', async () => {
    const { element } = await render({
      members: [
        loadedMembers([
          member(),
          member({
            accountId: 'a2',
            name: 'Carlos Silva',
            email: 'carlos@acme.test',
            role: 'member',
            status: 'blocked',
          }),
        ]),
      ],
    });
    const [first, second] = Array.from(
      section(element, 'organization-members-title').querySelectorAll('app-member-row'),
    );

    expect(first.querySelector('a')?.getAttribute('href')).toBe('/platform/accounts/a1');
    expect(first.textContent).toContain('Ana Beatriz');
    expect(first.textContent).toContain('ana@acme.test');
    expect(Array.from(first.querySelectorAll('app-chip')).map((chip) => chip.textContent)).toEqual([
      'Administrator',
    ]);
    expect(second.querySelector('a')?.getAttribute('href')).toBe('/platform/accounts/a2');
    expect(Array.from(second.querySelectorAll('app-chip')).map((chip) => chip.textContent)).toEqual(
      ['Member', 'Blocked'],
    );
    expect(
      section(element, 'organization-members-title').querySelector('h2')?.textContent,
    ).toContain('2');
  });

  it('lists the pending invitations with role, expiry and the Expired chip', async () => {
    const { element } = await render({
      invitations: [
        loadedInvitations([
          invitation(),
          invitation({
            invitationId: 'i2',
            email: 'old@acme.test',
            role: 'administrator',
            expired: true,
          }),
        ]),
      ],
    });
    const [first, second] = Array.from(
      section(element, 'organization-invitations-title').querySelectorAll('li'),
    );

    expect(first.textContent).toContain('new@acme.test');
    expect(Array.from(first.querySelectorAll('app-chip')).map((chip) => chip.textContent)).toEqual([
      'Member',
    ]);
    expect(first.querySelector('time')?.getAttribute('datetime')).toBe('2026-12-14T10:00:00Z');
    expect(Array.from(second.querySelectorAll('app-chip')).map((chip) => chip.textContent)).toEqual(
      ['Administrator', 'Expired'],
    );
  });

  it('says when there are no pending invitations', async () => {
    const { element } = await render();

    expect(section(element, 'organization-invitations-title').textContent).toContain(
      'No pending invitations.',
    );
  });

  it('offers no member management action anywhere on the page', async () => {
    const { element } = await render({
      members: [loadedMembers()],
      invitations: [loadedInvitations([invitation()])],
    });

    for (const id of ['organization-members-title', 'organization-invitations-title']) {
      expect(section(element, id).querySelector('button')).toBeNull();
    }
  });

  it('pages the members and the invitations independently', async () => {
    const { element, fixture, loadMembers, loadInvitations } = await render({
      members: [
        loadedMembers([member()], { total: 45 }),
        loadedMembers([member()], { page: 2, total: 45 }),
      ],
      invitations: [
        loadedInvitations([invitation()], { total: 45 }),
        loadedInvitations([invitation()], { page: 3, total: 45 }),
      ],
    });
    const next = (id: string) =>
      Array.from(section(element, id).querySelectorAll('app-pager button')).find(
        (button) => button.textContent.trim() === 'Next',
      );

    next('organization-members-title')?.dispatchEvent(new Event('click'));
    await fixture.whenStable();

    expect(loadMembers).toHaveBeenLastCalledWith('o1', 2);
    expect(loadInvitations).toHaveBeenCalledTimes(1);
    expect(section(element, 'organization-members-title').textContent).toContain('Page 2 of 3');

    next('organization-invitations-title')?.dispatchEvent(new Event('click'));
    await fixture.whenStable();

    expect(loadInvitations).toHaveBeenLastCalledWith('o1', 2);
    expect(section(element, 'organization-invitations-title').textContent).toContain('Page 3 of 3');
  });

  it('shows an inline failure and keeps the page when changing the members page fails', async () => {
    const { element, fixture } = await render({
      members: [loadedMembers([member()], { total: 45 })],
    });
    const next = Array.from(
      section(element, 'organization-members-title').querySelectorAll('app-pager button'),
    ).find((button) => button.textContent.trim() === 'Next');

    next?.dispatchEvent(new Event('click'));
    await fixture.whenStable();

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Something went wrong. Try again.',
    );
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Acme Ltd');
  });

  it('says when an invitation expired and when the others expire', async () => {
    const { element } = await render({
      invitations: [
        loadedInvitations([invitation({ expired: true }), invitation({ invitationId: 'i2' })]),
      ],
    });
    const rows = Array.from(
      section(element, 'organization-invitations-title').querySelectorAll('li'),
    );

    expect(rows[0].textContent).toContain('Expired on');
    expect(rows[1].textContent).toContain('Expires');
    expect(rows[1].textContent).not.toContain('Expired on');
  });

  it('shows the status section after the pending invitations', async () => {
    const { element } = await render();
    const titles = Array.from(element.querySelectorAll('section h2')).map((title) => title.id);

    expect(titles).toEqual([
      'organization-members-title',
      'organization-invitations-title',
      'organization-status-title',
    ]);
  });

  it('hides the pagers with one page', async () => {
    const { element } = await render({ invitations: [loadedInvitations([invitation()])] });

    expect(element.querySelector('app-pager nav')).toBeNull();
  });

  it('puts the way back to the organizations above the title', async () => {
    const { element } = await render();

    expect(
      element.querySelector('app-platform-header a[platformBack][href="/platform/organizations"]')
        ?.textContent,
    ).toContain('Back to organizations');
  });

  it('shows the forbidden state with a way back to Security', async () => {
    const { element } = await render({
      detail: [{ kind: 'forbidden' }],
      members: [{ kind: 'forbidden' }],
      invitations: [{ kind: 'forbidden' }],
    });

    expect(element.querySelector('h1')?.textContent.trim()).toBe("You can't open this page");
    expect(element.querySelector('a[href="/account/security"]')).not.toBeNull();
  });

  it('says when the organization cannot be found and links back to the list', async () => {
    const { element } = await render({
      detail: [{ kind: 'notFound' }],
      members: [{ kind: 'notFound' }],
      invitations: [{ kind: 'notFound' }],
    });

    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't find this organization");
    expect(element.querySelector('a[href="/platform/organizations"]')?.textContent.trim()).toBe(
      'Back to organizations',
    );
  });

  it('offers to try again after a failure', async () => {
    const { element, fixture, loadDetail } = await render({
      detail: [{ kind: 'failed' }, loadedDetail()],
      members: [{ kind: 'failed' }, loadedMembers()],
      invitations: [{ kind: 'failed' }, loadedInvitations()],
    });

    element.querySelector('button')?.click();
    await fixture.whenStable();

    expect(loadDetail).toHaveBeenCalledTimes(2);
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Acme Ltd');
  });

  it('keeps a very long name inside the page', async () => {
    const { element } = await render({
      detail: [loadedDetail({ name: 'Maximiliano '.repeat(15) })],
    });

    expect(element.querySelector('h1')?.className).toContain('break-words');
  });

  describe('status section', () => {
    function statusButton(element: HTMLElement): HTMLButtonElement {
      const found = section(element, 'organization-status-title').querySelector('button');

      if (found === null) {
        throw new Error('The status button was not rendered');
      }

      return found;
    }

    it('offers Suspend for an active organization', async () => {
      const { element } = await render();

      expect(statusButton(element).textContent.trim()).toBe('Suspend organization');
      expect(statusButton(element).disabled).toBe(false);
    });

    it('offers Reactivate for a suspended organization', async () => {
      const { element } = await render({ detail: [loadedDetail({ status: 'suspended' })] });

      expect(statusButton(element).textContent.trim()).toBe('Reactivate organization');
      expect(statusButton(element).disabled).toBe(false);
    });

    it.each(['needsConfiguration', 'preparing'])(
      'disables Suspend for a %s organization and says why',
      async (status) => {
        const { element } = await render({ detail: [loadedDetail({ status })] });
        const button = statusButton(element);

        expect(button.getAttribute('aria-disabled')).toBe('true');
        expect(button.getAttribute('aria-describedby')).toBe('organization-suspend-reason');
        expect(element.querySelector('#organization-suspend-reason')?.textContent.trim()).toBe(
          'Only active organizations can be suspended.',
        );
      },
    );

    it('opens the dialog with the loaded organization and shows the updated status', async () => {
      const suspended = { ...detail, status: 'suspended', version: '4' };
      const { element, fixture, open } = await render({
        dialogResult: { kind: 'changed', organization: suspended },
      });

      statusButton(element).click();
      await fixture.whenStable();

      expect(open).toHaveBeenCalledTimes(1);
      expect(element.querySelector('app-platform-header app-chip')?.textContent).toBe('Suspended');
      expect(element.querySelector('[role="status"]')?.textContent).toContain(
        'Organization suspended.',
      );
      expect(statusButton(element).textContent.trim()).toBe('Reactivate organization');
    });

    it('keeps the same button, so focus stays, when Suspend turns into Reactivate', async () => {
      const { element, fixture } = await render({
        dialogResult: { kind: 'changed', organization: { ...detail, status: 'suspended' } },
      });
      const before = statusButton(element);

      before.click();
      await fixture.whenStable();

      expect(statusButton(element)).toBe(before);
    });

    it('announces a reactivation', async () => {
      const { element, fixture } = await render({
        detail: [loadedDetail({ status: 'suspended' })],
        dialogResult: { kind: 'changed', organization: detail },
      });

      statusButton(element).click();
      await fixture.whenStable();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
        'Organization reactivated.',
      );
    });

    it('reloads and shows the version notice after a stale answer', async () => {
      const { element, fixture, loadDetail } = await render({
        detail: [loadedDetail(), loadedDetail({ name: 'Acme Brasil', version: '9' })],
        members: [loadedMembers(), loadedMembers()],
        invitations: [loadedInvitations(), loadedInvitations()],
        dialogResult: { kind: 'stale' },
      });

      statusButton(element).click();
      await fixture.whenStable();

      expect(loadDetail).toHaveBeenCalledTimes(2);
      expect(element.querySelector('h1')?.textContent.trim()).toBe('Acme Brasil');
      expect(element.querySelector('[role="alert"]')?.textContent).toContain(
        'Someone else changed this organization',
      );
    });

    it.each([
      ['forbidden', "You can't open this page"],
      ['notFound', "We can't find this organization"],
    ] as const)('shows the %s state when the dialog reports it', async (kind, title) => {
      const { element, fixture } = await render({ dialogResult: { kind } });

      statusButton(element).click();
      await fixture.whenStable();

      expect(element.querySelector('h1')?.textContent.trim()).toBe(title);
    });

    it('changes nothing when the dialog is cancelled', async () => {
      const { element, fixture } = await render();

      statusButton(element).click();
      await fixture.whenStable();

      expect(element.querySelector('app-platform-header app-chip')?.textContent).toBe('Active');
    });
  });
});
