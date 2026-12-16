import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, type MockInstance, vi } from 'vitest';

import { MyOrganizationResponse } from '../../../api/generated/model';
import { CurrentAccount } from '../../../core/session/current-account';
import { OrganizationAccessNotice } from '../organization-access-notice';
import { Organizations } from '../organizations';
import { OrganizationsPage } from './organizations-page';

function organization(overrides: Partial<MyOrganizationResponse>): MyOrganizationResponse {
  return {
    organizationId: 'a',
    name: 'Acme Ltd',
    status: 'active',
    logoVersion: null,
    needsConfiguration: false,
    ready: true,
    role: 'administrator',
    ...overrides,
  };
}

describe('OrganizationsPage', () => {
  async function render(
    items: readonly MyOrganizationResponse[] | null,
    lostAccess = false,
    platformAdministrator = false,
  ): Promise<{
    element: HTMLElement;
    navigate: MockInstance<Router['navigate']>;
    list: ReturnType<typeof vi.fn>;
  }> {
    const list = vi.fn(() => Promise.resolve(items));
    const notice = new OrganizationAccessNotice();

    if (lostAccess) {
      notice.announce('lostAccess');
    }

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: Organizations, useValue: { list } },
        { provide: OrganizationAccessNotice, useValue: notice },
        {
          provide: CurrentAccount,
          useValue: { isPlatformAdministrator: () => platformAdministrator },
        },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(OrganizationsPage);
    await fixture.whenStable();

    return { element: fixture.nativeElement as HTMLElement, navigate, list };
  }

  const two = [
    organization({ organizationId: 'a', name: 'Acme Ltd', logoVersion: 'v1' }),
    organization({
      organizationId: 'b',
      name: null,
      status: 'needsConfiguration',
      needsConfiguration: true,
    }),
  ];

  it('lists each organization with logo or initials, name and status', async () => {
    const { element } = await render(two);

    const rows = Array.from(element.querySelectorAll('li'));

    expect(rows).toHaveLength(2);
    expect(rows[0]?.querySelector('img')?.getAttribute('src')).toBe(
      '/api/organizations/a/logo?v=v1',
    );
    expect(rows[0]?.textContent).toContain('Acme Ltd');
    expect(rows[0]?.textContent).toContain('Active');
    expect(rows[1]?.textContent).toContain('Not named yet');
    expect(rows[1]?.textContent).toContain('Needs configuration');
  });

  it('offers Members, Settings and Set up with the name of each organization', async () => {
    const { element } = await render(two);

    const links = Array.from(element.querySelectorAll('li a')).map((link) => [
      link.textContent.trim(),
      link.getAttribute('href'),
      link.getAttribute('aria-label'),
    ]);

    expect(links).toEqual([
      ['Members', '/organizations/a/members', 'Members of Acme Ltd'],
      ['Settings', '/organizations/a/settings', 'Settings of Acme Ltd'],
      ['Set up', '/organizations/b/configure', 'Set up Not named yet'],
    ]);
  });

  it('shows the role of the person in each organization', async () => {
    const { element } = await render([
      organization({ organizationId: 'a', role: 'administrator' }),
      organization({ organizationId: 'b', role: 'member' }),
    ]);
    const rows = Array.from(element.querySelectorAll('li'));

    expect(rows[0]?.textContent).toContain('Administrator');
    expect(rows[1]?.textContent).toContain('Member');
  });

  it('gives a member Members only, never Settings', async () => {
    const { element } = await render([
      organization({ organizationId: 'a', role: 'administrator' }),
      organization({ organizationId: 'b', role: 'member' }),
    ]);
    const memberRow = element.querySelectorAll('li')[1];

    expect(
      Array.from(memberRow.querySelectorAll('a')).map((link) => link.textContent.trim()),
    ).toEqual(['Members']);
  });

  it('offers no Members link while an organization is not active', async () => {
    const { element } = await render([
      organization({ needsConfiguration: true, status: 'needsConfiguration' }),
      organization({
        organizationId: 'c',
        needsConfiguration: true,
        status: 'needsConfiguration',
        role: 'member',
      }),
    ]);
    const rows = Array.from(element.querySelectorAll('li'));

    expect(rows[0]?.textContent).not.toContain('Members');
    expect(rows[1]?.querySelector('a')).toBeNull();
  });

  it('shows Preparing while the database is not ready', async () => {
    const { element } = await render([
      organization({ needsConfiguration: true, ready: false, status: 'needsConfiguration' }),
      organization({ organizationId: 'c' }),
    ]);

    expect(element.querySelector('li')?.textContent).toContain('Preparing');
  });

  it('goes straight to the overview with a single active organization', async () => {
    const { navigate } = await render([organization({})]);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/organizations', 'a'], {
      replaceUrl: true,
    });
  });

  it('goes straight to the configuration of a single organization that needs it', async () => {
    const { navigate } = await render([
      organization({ needsConfiguration: true, status: 'needsConfiguration' }),
    ]);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/organizations', 'a', 'configure'], {
      replaceUrl: true,
    });
  });

  it('goes straight to the overview when the only organization is one the person belongs to as a member', async () => {
    const { navigate } = await render([organization({ role: 'member' })]);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/organizations', 'a'], {
      replaceUrl: true,
    });
  });

  it('stays on the list for a single member organization that is not active', async () => {
    const { navigate, element } = await render([
      organization({ role: 'member', needsConfiguration: true, status: 'needsConfiguration' }),
    ]);

    expect(navigate).not.toHaveBeenCalled();
    expect(element.querySelectorAll('li')).toHaveLength(1);
  });

  it('tells the person they lost access and does not redirect', async () => {
    const { navigate, element } = await render([organization({})], true);

    expect(navigate).not.toHaveBeenCalled();
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'You no longer have access to that organization.',
    );
  });

  it('shows the no-organization state with how to join', async () => {
    const { element } = await render([]);

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Organizations');
    expect(element.querySelector('h2')?.textContent.trim()).toBe(
      "You're not part of any organization yet",
    );
    expect(element.textContent).toContain('An administrator of an organization can invite you.');
    expect(element.querySelector('a[href="/platform/organizations"]')).toBeNull();
  });

  it('offers platform administrators a way to platform administration when there is none', async () => {
    const { element } = await render([], false, true);

    expect(element.querySelector('a[href="/platform/organizations"]')?.textContent.trim()).toBe(
      'Go to platform administration',
    );
  });

  it('offers to try again when the list cannot be loaded', async () => {
    const { element, list } = await render(null);

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Organizations');
    expect(element.querySelector('h2')?.textContent.trim()).toBe(
      "We can't load your organizations",
    );
    list.mockResolvedValue(two);
    element.querySelector('button')?.click();
    await vi.waitFor(() => {
      expect(element.querySelectorAll('li')).toHaveLength(2);
    });
  });

  it('has no landmark, language selector or Security link of its own', async () => {
    const { element } = await render(two);

    expect(element.querySelector('main')).toBeNull();
    expect(element.querySelector('app-language-selector')).toBeNull();
    expect(element.querySelector('a[href="/account/security"]')).toBeNull();
  });

  it('keeps the status pills on one line', async () => {
    const { element } = await render(two);

    const pill = Array.from(element.querySelectorAll('li app-chip')).find(
      (span) => span.textContent.trim() === 'Active',
    );

    expect(pill?.classList).toContain('whitespace-nowrap');
    expect(pill?.classList).toContain('shrink-0');
  });
});
