import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatMenuHarness } from '@angular/material/menu/testing';
import { ActivatedRoute, provideRouter, Router } from '@angular/router';
import { Observable, of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';

import {
  MemberResponse,
  MyOrganizationResponse,
  PendingMemberInvitationResponse,
} from '../../../../api/generated/model';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { Organizations } from '../../organizations';
import { CancelMemberInvitationDialog } from '../cancel-member-invitation-dialog/cancel-member-invitation-dialog';
import { ChangeInvitationEmailDialog } from '../change-invitation-email-dialog/change-invitation-email-dialog';
import { InviteMemberDialog } from '../invite-member-dialog/invite-member-dialog';
import {
  MemberLoad,
  Members,
  MembersList,
  MemberInvitationOutcome,
  PendingInvitationsPage,
} from '../members';
import { OrganizationAccessNotice } from '../../organization-access-notice';
import { MembersPage } from './members-page';

const organization: MyOrganizationResponse = {
  organizationId: 'org-1',
  name: 'Acme Ltd',
  status: 'active',
  logoVersion: null,
  needsConfiguration: false,
  ready: true,
  role: 'administrator',
};

function member(overrides: Partial<MemberResponse>): MemberResponse {
  return {
    accountId: 'a',
    name: 'Ana Barros',
    email: 'ana@example.com',
    isSelf: false,
    photoVersion: null,
    ...overrides,
  };
}

function invitation(
  overrides: Partial<PendingMemberInvitationResponse>,
): PendingMemberInvitationResponse {
  return {
    invitationId: 'i1',
    email: 'joao@example.com',
    role: 'member',
    sentAt: '2026-12-08T10:02:00Z',
    expiresAt: '2026-12-09T10:02:00Z',
    expired: false,
    ...overrides,
  };
}

function list(items: MemberResponse[], viewerRole: string, total = items.length): MembersList {
  return { items, page: 1, total, viewerRole };
}

interface Setup {
  readonly active?: MemberLoad<MembersList>;
  readonly organizations?: readonly MyOrganizationResponse[] | null;
  readonly pending?: PendingInvitationsPage;
  readonly blocked?: MembersList;
  readonly dialogResult?: unknown;
  readonly announced?: 'removed';
}

describe('MembersPage', () => {
  const resend = vi.fn<() => Promise<MemberInvitationOutcome>>();

  async function render(setup: Setup) {
    const listMembers = vi.fn(() =>
      Promise.resolve(
        setup.active ?? { kind: 'loaded' as const, value: list([member({})], 'member') },
      ),
    );
    const listPending = vi.fn((_id: string, page: number) =>
      Promise.resolve({
        kind: 'loaded' as const,
        value: setup.pending ?? { items: [], page, total: 0 },
      }),
    );
    const listBlocked = vi.fn(() =>
      Promise.resolve({
        kind: 'loaded' as const,
        value: setup.blocked ?? list([], 'administrator'),
      }),
    );
    const open =
      vi.fn<(component: unknown, config: unknown) => { afterClosed: () => Observable<unknown> }>();
    open.mockReturnValue({ afterClosed: () => of(setup.dialogResult) });
    const notice = new OrganizationAccessNotice();

    if (setup.announced !== undefined) {
      notice.announce(setup.announced);
    }

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: new Map([['organizationId', 'org-1']]) } },
        },
        {
          provide: Organizations,
          useValue: {
            list: () =>
              Promise.resolve(
                setup.organizations === undefined ? [organization] : setup.organizations,
              ),
          },
        },
        { provide: Members, useValue: { listMembers, listPending, listBlocked, resend } },
        { provide: MatDialog, useValue: { open } },
        { provide: OrganizationAccessNotice, useValue: notice },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage: vi.fn() } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(MembersPage);
    await fixture.whenStable();

    return {
      fixture,
      element: fixture.nativeElement as HTMLElement,
      loader: TestbedHarnessEnvironment.loader(fixture),
      listMembers,
      listPending,
      listBlocked,
      open,
      navigate,
      notice,
    };
  }

  const administratorList: Setup = {
    active: {
      kind: 'loaded',
      value: list(
        [member({ isSelf: true }), member({ accountId: 'b', name: 'Carla Dias' })],
        'administrator',
        21,
      ),
    },
    pending: {
      items: [
        invitation({}),
        invitation({ invitationId: 'i2', email: 'old@example.com', expired: true, sentAt: null }),
      ],
      page: 1,
      total: 120,
    },
    blocked: list(
      [member({ accountId: 'c', name: 'Eva Fontes', email: 'eva@example.com' })],
      'administrator',
      120,
    ),
  };

  it('shows the active members with avatar, name, e-mail and the You chip', async () => {
    const { element } = await render(administratorList);
    const rows = Array.from(element.querySelectorAll('#members-active-title + ul li'));

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Members');
    expect(element.textContent).toContain('Acme Ltd');
    expect(rows).toHaveLength(2);
    expect(rows[0]?.textContent).toContain('Ana Barros');
    expect(rows[0]?.textContent).toContain('ana@example.com');
    expect(rows[0]?.textContent).toContain('You');
    expect(rows[1]?.textContent).not.toContain('You');
    expect(rows[1]?.querySelector('a')?.getAttribute('href')).toBe(
      '/organizations/org-1/members/b',
    );
  });

  it('shows a member only the active list', async () => {
    const { element, listPending, listBlocked } = await render({});

    expect(element.querySelector('#members-pending-title')).toBeNull();
    expect(element.querySelector('#members-blocked-title')).toBeNull();
    expect(element.textContent).not.toContain('Invite member');
    expect(element.textContent).not.toContain('Settings');
    expect(listPending).not.toHaveBeenCalled();
    expect(listBlocked).not.toHaveBeenCalled();
  });

  it('shows an administrator the invite action, Settings, pending invitations and blocked members', async () => {
    const { element } = await render(administratorList);
    const pending = element.querySelector('[aria-labelledby="members-pending-title"]');
    const blocked = element.querySelector('[aria-labelledby="members-blocked-title"]');

    expect(element.textContent).toContain('Invite member');
    expect(element.querySelector('a[href="/organizations/org-1/settings"]')).not.toBeNull();
    expect(pending?.textContent).toContain('joao@example.com');
    expect(pending?.textContent).toContain('Expired');
    expect(pending?.textContent).toContain('Sending…');
    expect(blocked?.textContent).toContain('Eva Fontes');
    expect(blocked?.textContent).toContain('Blocked');
  });

  it('shows the empty states in plain sentences', async () => {
    const { element } = await render({
      active: { kind: 'loaded', value: list([member({})], 'administrator') },
    });

    expect(element.textContent).toContain('No pending invitations.');
    expect(element.textContent).toContain('No blocked members.');
  });

  it('pages each list on its own and names each pager', async () => {
    const { element, listMembers, listPending } = await render(administratorList);
    const pagers = Array.from(element.querySelectorAll('nav'));

    expect(pagers.map((pager) => pager.getAttribute('aria-label'))).toEqual([
      'Members pages',
      'Pending invitations pages',
      'Blocked members pages',
    ]);

    pagers[0]?.querySelectorAll('button')[1]?.click();

    expect(listMembers).toHaveBeenLastCalledWith('org-1', 2);
    expect(listPending).toHaveBeenCalledTimes(1);
  });

  it('shows a pager only when there is more than one page', async () => {
    const { element } = await render({
      ...administratorList,
      active: { kind: 'loaded', value: list([member({})], 'administrator', 3) },
      pending: { items: [invitation({})], page: 1, total: 1 },
      blocked: list([], 'administrator'),
    });

    expect(element.querySelectorAll('nav')).toHaveLength(0);
  });

  it('says which page it is on and how many there are', async () => {
    const { element } = await render(administratorList);

    expect(element.querySelector('nav [role="status"]')?.textContent.trim()).toBe('Page 1 of 2');
  });

  it('keeps long names and e-mails breakable', async () => {
    const longName = 'Maximiliano '.repeat(12);
    const longEmail = `${'very.long.local.part'.repeat(5)}@subdomain.example.com`;
    const { element } = await render({
      active: {
        kind: 'loaded',
        value: list([member({ name: longName, email: longEmail })], 'member'),
      },
    });
    const row = element.querySelector('#members-active-title + ul li');

    expect(row?.querySelector('.break-words')).not.toBeNull();
    expect(row?.querySelectorAll('wbr').length).toBeGreaterThan(1);
  });

  it.each([['lostAccess' as const], ['failed' as const]])(
    'handles a %s members answer',
    async (kind) => {
      const { element, navigate, notice } = await render({ active: { kind } });

      if (kind === 'lostAccess') {
        expect(navigate).toHaveBeenCalledWith(['/organizations'], { replaceUrl: true });
        expect(notice.take('lostAccess')).toBe(true);
      } else {
        expect(navigate).not.toHaveBeenCalled();
        expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't load the members");
      }
    },
  );

  it('goes back to My organizations when the organization is not in the list', async () => {
    const { navigate } = await render({ organizations: [] });

    expect(navigate).toHaveBeenCalledWith(['/organizations'], { replaceUrl: true });
  });

  it('shows an error when the organizations cannot be loaded', async () => {
    const { element } = await render({ organizations: null });

    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't load the members");
  });

  it('announces a removal that brought the person here', async () => {
    const { element } = await render({ announced: 'removed' });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Member removed.');
  });

  it('keeps the announcement region in the page while it loads', async () => {
    const { element } = await render({ active: { kind: 'failed' } });

    expect(element.querySelector('[role="status"]')).not.toBeNull();
  });

  it('leaves the page focus alone and does not reload when the invite dialog is cancelled', async () => {
    const { element, listPending, fixture } = await render({
      ...administratorList,
      dialogResult: false,
    });
    const invite = Array.from(element.querySelectorAll('button')).find(
      (button) => button.textContent.trim() === 'Invite member',
    );

    invite?.focus();
    invite?.click();
    await fixture.whenStable();

    expect(listPending).toHaveBeenCalledTimes(1);
    expect(document.activeElement).toBe(invite);
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('');
  });

  it.each([
    ['Invite member', undefined],
    ['Manage', 'Change e-mail'],
    ['Manage', 'Cancel invitation'],
  ])('goes back to My organizations when a dialog reports lost access', async (opener, item) => {
    const { element, navigate, notice, fixture, loader } = await render({
      ...administratorList,
      dialogResult: { kind: 'lostAccess' },
    });

    if (item === undefined) {
      Array.from(element.querySelectorAll('button'))
        .find((button) => button.textContent.trim() === opener)
        ?.click();
    } else {
      const menu = await loader.getHarness(MatMenuHarness);
      await menu.open();
      await (await menu.getItems({ text: item }))[0]?.click();
    }

    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/organizations'], { replaceUrl: true });
    expect(notice.take('lostAccess')).toBe(true);
  });

  it('goes back to My organizations when resending reports lost access', async () => {
    resend.mockResolvedValue({ kind: 'lostAccess' });
    const { navigate, notice, loader } = await render(administratorList);
    const menu = await loader.getHarness(MatMenuHarness);

    await menu.open();
    await (await menu.getItems({ text: 'Resend invitation' }))[0]?.click();

    expect(navigate).toHaveBeenCalledWith(['/organizations'], { replaceUrl: true });
    expect(notice.take('lostAccess')).toBe(true);
  });

  it('opens the invite dialog and announces the sent invitation', async () => {
    const { element, open, listPending, fixture } = await render({
      ...administratorList,
      dialogResult: true,
    });

    Array.from(element.querySelectorAll('button'))
      .find((button) => button.textContent.trim() === 'Invite member')
      ?.click();
    await fixture.whenStable();

    expect(open.mock.calls[0]?.[0]).toBe(InviteMemberDialog);
    expect(listPending).toHaveBeenCalledTimes(2);
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Invitation sent.');
  });

  describe('Manage menu', () => {
    async function openMenu(setup: Setup) {
      const rendered = await render(setup);
      const menu = await rendered.loader.getHarness(MatMenuHarness);
      await menu.open();

      return { ...rendered, menu };
    }

    it('offers resend, change e-mail and cancel', async () => {
      const { menu } = await openMenu(administratorList);

      expect((await menu.getItems()).length).toBe(3);
      expect(await Promise.all((await menu.getItems()).map((item) => item.getText()))).toEqual([
        'Resend invitation',
        'Change e-mail',
        'Cancel invitation',
      ]);
    });

    it('names the menu button after the invitation e-mail', async () => {
      const { element } = await render(administratorList);

      expect(element.querySelector('#manage-i1')?.getAttribute('aria-label')).toBe(
        'Manage the invitation for joao@example.com',
      );
    });

    it('resends the invitation and says so', async () => {
      resend.mockResolvedValue({ kind: 'done' });
      const { menu, element, listPending } = await openMenu(administratorList);

      await (await menu.getItems({ text: 'Resend invitation' }))[0]?.click();

      expect(resend).toHaveBeenCalledWith('org-1', 'i1');
      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
        'Invitation sent again.',
      );
      expect(listPending).toHaveBeenCalledTimes(2);
    });

    it('shows a rate limit when resending is limited', async () => {
      resend.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 30 });
      const { menu, element } = await openMenu(administratorList);

      await (await menu.getItems({ text: 'Resend invitation' }))[0]?.click();

      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    });

    it('shows a failure as an alert', async () => {
      resend.mockResolvedValue({ kind: 'failed', problemCode: 'invitation.notPending' });
      const { menu, element } = await openMenu(administratorList);

      await (await menu.getItems({ text: 'Resend invitation' }))[0]?.click();

      expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
        'This invitation can no longer be changed.',
      );
    });

    it.each([
      ['Change e-mail', ChangeInvitationEmailDialog, 'Invitation sent to the new address.'],
      ['Cancel invitation', CancelMemberInvitationDialog, 'Invitation cancelled.'],
    ])('opens the %s dialog and announces the result', async (text, dialog, announced) => {
      const { menu, element, open } = await openMenu({ ...administratorList, dialogResult: true });

      await (await menu.getItems({ text }))[0]?.click();

      expect(open.mock.calls[0]?.[0]).toBe(dialog);
      expect(open.mock.calls[0]?.[1]).toMatchObject({
        data: { organizationId: 'org-1', invitationId: 'i1', email: 'joao@example.com' },
      });
      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(announced);
    });
  });
});
