import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, provideRouter, Router } from '@angular/router';
import { Observable, of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';

import { MemberDetailResponse } from '../../../../api/generated/model';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { BlockMemberDialog } from '../block-member-dialog/block-member-dialog';
import { ChangeRoleDialog } from '../change-role-dialog/change-role-dialog';
import { MembershipDialogResult } from '../membership-dialog';
import { MemberLoad, Members } from '../members';
import { OrganizationAccessNotice } from '../../organization-access-notice';
import { RemoveMemberDialog } from '../remove-member-dialog/remove-member-dialog';
import { MemberDetailPage } from './member-detail-page';

const detail: MemberDetailResponse = {
  accountId: 'm1',
  name: 'Carla Dias',
  email: 'carla@example.com',
  role: 'member',
  status: 'active',
  joinedAt: '2026-12-08T10:00:00Z',
  isSelf: false,
  version: '7',
  viewerRole: 'administrator',
  photoVersion: null,
};

describe('MemberDetailPage', () => {
  async function render(
    outcomes: readonly MemberLoad<MemberDetailResponse>[],
    dialogResult?: MembershipDialogResult,
  ) {
    const queue = [...outcomes];
    const load = vi.fn(() => Promise.resolve(queue.shift() ?? { kind: 'failed' as const }));
    const open =
      vi.fn<(component: unknown, config: unknown) => { afterClosed: () => Observable<unknown> }>();
    open.mockReturnValue({ afterClosed: () => of(dialogResult) });
    const notice = new OrganizationAccessNotice();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: new Map([
                ['organizationId', 'org-1'],
                ['accountId', 'm1'],
              ]),
            },
          },
        },
        { provide: Members, useValue: { detail: load } },
        { provide: MatDialog, useValue: { open } },
        { provide: OrganizationAccessNotice, useValue: notice },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage: vi.fn() } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(MemberDetailPage);
    await fixture.whenStable();

    return { fixture, element: fixture.nativeElement as HTMLElement, load, open, navigate, notice };
  }

  function buttons(element: HTMLElement): HTMLButtonElement[] {
    return Array.from(element.querySelectorAll('section button'));
  }

  function loaded(overrides: Partial<MemberDetailResponse> = {}): MemberLoad<MemberDetailResponse> {
    return { kind: 'loaded', value: { ...detail, ...overrides } };
  }

  it('shows avatar, name, e-mail, role, status and joined date', async () => {
    const { element } = await render([loaded()]);

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Carla Dias');
    expect(element.querySelector('app-avatar')).not.toBeNull();
    expect(element.textContent).toContain('carla@example.com');
    expect(element.querySelector('dl')?.textContent).toContain('Member');
    expect(element.querySelector('dl')?.textContent).toContain('Active');
    expect(element.querySelector('dl time')?.getAttribute('datetime')).toBe('2026-12-08T10:00:00Z');
  });

  it('shows the photo of the member when there is one', async () => {
    const { element } = await render([loaded({ photoVersion: 'abc' })]);

    expect(element.querySelector('app-avatar img')?.getAttribute('src')).toBe(
      '/api/accounts/m1/photo?v=abc',
    );
  });

  it('shows a blocked status', async () => {
    const { element } = await render([loaded({ status: 'blocked' })]);

    expect(element.querySelector('dl')?.textContent).toContain('Blocked');
    expect(buttons(element).map((button) => button.textContent.trim())).toEqual([
      'Change role',
      'Unblock member',
      'Remove from organization',
    ]);
  });

  it('shows an administrator the three actions in order', async () => {
    const { element } = await render([loaded()]);

    expect(buttons(element).map((button) => button.textContent.trim())).toEqual([
      'Change role',
      'Block member',
      'Remove from organization',
    ]);
    expect(buttons(element).every((button) => button.getAttribute('aria-disabled') === null)).toBe(
      true,
    );
  });

  it('shows a member no actions', async () => {
    const { element } = await render([loaded({ viewerRole: 'member' })]);

    expect(element.querySelector('#member-access-title')).toBeNull();
    expect(element.querySelector('a[href="/organizations/org-1/members"]')).not.toBeNull();
  });

  it('disables the three actions on the own detail and says why', async () => {
    const { element } = await render([loaded({ isSelf: true })]);
    const reason = element.querySelector('#member-self-reason');

    expect(reason?.textContent.trim()).toBe(
      "You can't change your own membership. Ask another administrator.",
    );
    expect(buttons(element)).toHaveLength(3);

    for (const button of buttons(element)) {
      expect(button.getAttribute('aria-disabled')).toBe('true');
      expect(button.getAttribute('aria-describedby')).toBe('member-self-reason');
    }
  });

  it.each([
    [0, ChangeRoleDialog, 'Role changed.'],
    [1, BlockMemberDialog, 'Member blocked.'],
  ])(
    'opens dialog %i with the loaded version and shows the updated member',
    async (index, dialog, text) => {
      const updated = { ...detail, role: 'administrator', version: '8' };
      const { element, open, fixture } = await render([loaded()], {
        kind: 'changed',
        member: updated,
      });

      buttons(element)[index]?.click();
      await fixture.whenStable();

      expect(open.mock.calls[0]?.[0]).toBe(dialog);
      expect(open.mock.calls[0]?.[1]).toMatchObject({
        data: { organizationId: 'org-1', member: { version: '7' } },
      });
      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(text);
      expect(element.querySelector('dl')?.textContent).toContain('Administrator');
    },
  );

  it('announces an unblock', async () => {
    const { element, fixture } = await render([loaded({ status: 'blocked' })], {
      kind: 'changed',
      member: { ...detail, status: 'active' },
    });

    buttons(element)[1]?.click();
    await fixture.whenStable();

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Member unblocked.');
  });

  it('keeps everything as it was when a dialog is dismissed', async () => {
    const { element, fixture } = await render([loaded()]);

    buttons(element)[0]?.click();
    await fixture.whenStable();

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('');
  });

  it('returns to Members with a message after the removal', async () => {
    const { element, open, navigate, notice, fixture } = await render([loaded()], {
      kind: 'removed',
    });

    buttons(element)[2]?.click();
    await fixture.whenStable();

    expect(open.mock.calls[0]?.[0]).toBe(RemoveMemberDialog);
    expect(navigate).toHaveBeenCalledWith(['/organizations', 'org-1', 'members']);
    expect(notice.take('removed')).toBe(true);
  });

  it('reloads the detail and says so after a stale version', async () => {
    const { element, load, fixture } = await render(
      [loaded(), loaded({ role: 'administrator', version: '9' })],
      { kind: 'stale' },
    );

    buttons(element)[0]?.click();
    await fixture.whenStable();

    expect(load).toHaveBeenCalledTimes(2);
    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Someone else changed this member. We loaded the latest version. Review it and try again.',
    );
    expect(element.querySelector('dl')?.textContent).toContain('Administrator');
  });

  it('goes back to My organizations with a notice when access is lost', async () => {
    const { navigate, notice } = await render([{ kind: 'lostAccess' }]);

    expect(navigate).toHaveBeenCalledWith(['/organizations'], { replaceUrl: true });
    expect(notice.take('lostAccess')).toBe(true);
  });

  it('goes back to My organizations with a notice when a dialog reports lost access', async () => {
    const { element, navigate, notice, fixture } = await render([loaded()], {
      kind: 'lostAccess',
    });

    buttons(element)[0]?.click();
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/organizations'], { replaceUrl: true });
    expect(notice.take('lostAccess')).toBe(true);
  });

  it('puts the way back to the members in the header, apart from the actions', async () => {
    const { element } = await render([loaded()]);

    expect(element.querySelector('header a[href="/organizations/org-1/members"]')).not.toBeNull();
    expect(element.querySelector('[aria-labelledby="member-access-title"] a')).toBeNull();
  });

  it('says when the member cannot be found', async () => {
    const { element } = await render([{ kind: 'memberGone' }]);

    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't find this member");
    expect(element.querySelector('a')?.textContent.trim()).toBe('Back to members');
  });

  it('offers to try again after a failure', async () => {
    const { element, load, fixture } = await render([{ kind: 'failed' }, loaded()]);

    element.querySelector('button')?.click();
    await fixture.whenStable();

    expect(load).toHaveBeenCalledTimes(2);
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Carla Dias');
  });

  it('keeps a very long name and e-mail inside the page', async () => {
    const { element } = await render([
      loaded({ name: 'Maximiliano '.repeat(15), email: `${'x'.repeat(120)}@example.com` }),
    ]);

    expect(element.querySelector('h1')?.className).toContain('break-words');
    expect(element.querySelector('header p')?.className).toContain('break-all');
  });
});
