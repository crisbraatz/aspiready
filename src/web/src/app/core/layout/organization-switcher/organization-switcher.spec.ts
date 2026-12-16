import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatMenuHarness } from '@angular/material/menu/testing';
import { provideRouter } from '@angular/router';
import { describe, expect, it } from 'vitest';

import { MyOrganizationResponse } from '../../../api/generated/model';
import { CurrentUrl } from '../../navigation/current-url';
import { OrganizationContext } from '../../navigation/organization-context';
import { provideNavigation } from '../../navigation/provide-navigation';
import { CurrentAccount } from '../../session/current-account';
import { MyOrganizations } from '../../session/my-organizations';
import { OrganizationSwitcher } from './organization-switcher';

function organization(overrides: Partial<MyOrganizationResponse>): MyOrganizationResponse {
  return {
    organizationId: 'org-1',
    name: 'Acme Corp',
    status: 'active',
    logoVersion: null,
    needsConfiguration: false,
    ready: true,
    role: 'member',
    ...overrides,
  };
}

function describeOption(item: HTMLElement): string {
  const lines = Array.from(item.querySelectorAll('.truncate, .text-muted'));

  return (lines.length === 0 ? [item] : lines).map((line) => line.textContent.trim()).join(' ');
}

describe('OrganizationSwitcher', () => {
  async function render(options: {
    items: readonly MyOrganizationResponse[] | null;
    organizationId?: string | null;
    url?: string;
  }): Promise<{ element: HTMLElement; loader: HarnessLoader }> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideNavigation(
          { id: 'overview', area: 'app', label: 'Overview', icon: 'home', path: '', order: 10 },
          {
            id: 'members',
            area: 'app',
            label: 'Members',
            icon: 'group',
            path: 'members',
            order: 20,
            matches: ['members/'],
          },
          {
            id: 'settings',
            area: 'app',
            label: 'Settings',
            icon: 'settings',
            path: 'settings',
            order: 90,
            visible: (context) => context.organization?.role === 'administrator',
          },
        ),
        {
          provide: MyOrganizations,
          useValue: {
            items: signal(options.items),
            find: (id: string | null) =>
              options.items?.find((item) => item.organizationId === id) ?? null,
          },
        },
        {
          provide: OrganizationContext,
          useValue: { navigationOrganizationId: signal(options.organizationId ?? null) },
        },
        { provide: CurrentAccount, useValue: { isPlatformAdministrator: signal(false) } },
        { provide: CurrentUrl, useValue: { value: signal(options.url ?? '/organizations/org-1') } },
      ],
    });
    const fixture = TestBed.createComponent(OrganizationSwitcher);
    await fixture.whenStable();

    return {
      element: fixture.nativeElement as HTMLElement,
      loader: TestbedHarnessEnvironment.loader(fixture),
    };
  }

  async function itemsOf(loader: HarnessLoader): Promise<HTMLAnchorElement[]> {
    const menu = await loader.getHarness(MatMenuHarness);
    await menu.open();

    return Array.from(document.querySelectorAll<HTMLAnchorElement>('.mat-mdc-menu-panel a'));
  }

  it('shows nothing until the organizations are loaded', async () => {
    const { element } = await render({ items: null, organizationId: 'org-1' });

    expect(element.querySelector('button')).toBeNull();
  });

  it('shows the current organization with its logo and name', async () => {
    const { element } = await render({
      items: [organization({ logoVersion: 'v3' })],
      organizationId: 'org-1',
    });
    const button = element.querySelector('button');

    expect(button?.textContent).toContain('Acme Corp');
    expect(button?.getAttribute('aria-label')).toBe('Acme Corp, switch organization');
    expect(button?.querySelector('img')?.getAttribute('src')).toContain('org-1');
  });

  it('invites the person to choose when no organization is open', async () => {
    const { element } = await render({ items: [organization({})], organizationId: null });
    const button = element.querySelector('button');

    expect(button?.textContent).toContain('Choose an organization');
    expect(button?.getAttribute('aria-label')).toBe('Choose an organization');
    expect(button?.querySelector('app-organization-logo')).toBeNull();
  });

  it('truncates a very long name and keeps the full text available', async () => {
    const name = 'A'.repeat(180);
    const { element } = await render({ items: [organization({ name })], organizationId: 'org-1' });
    const label = element.querySelector('button span.truncate');

    expect(label?.getAttribute('title')).toBe(name);
  });

  it('lists only active organizations with role and the current one marked', async () => {
    const { loader } = await render({
      items: [
        organization({}),
        organization({ organizationId: 'org-2', name: 'Globex', role: 'administrator' }),
        organization({ organizationId: 'org-3', name: 'Initech', status: 'suspended' }),
        organization({ organizationId: 'org-4', name: null, status: 'needsConfiguration' }),
      ],
      organizationId: 'org-1',
    });

    const items = await itemsOf(loader);

    expect(items.map(describeOption)).toEqual([
      'Acme Corp Member',
      'Globex Administrator',
      'All organizations',
    ]);
    expect(items.map((item) => item.getAttribute('aria-current'))).toEqual(['true', null, null]);
    expect(items.at(-1)?.getAttribute('href')).toBe('/organizations');
  });

  it('keeps the section when it is visible in the other organization', async () => {
    const { loader } = await render({
      items: [
        organization({ role: 'administrator' }),
        organization({ organizationId: 'org-2', name: 'Globex', role: 'member' }),
      ],
      organizationId: 'org-1',
      url: '/organizations/org-1/members',
    });

    const items = await itemsOf(loader);

    expect(items[1].getAttribute('href')).toBe('/organizations/org-2/members');
  });

  it('maps member detail to Members', async () => {
    const { loader } = await render({
      items: [organization({}), organization({ organizationId: 'org-2', name: 'Globex' })],
      organizationId: 'org-1',
      url: '/organizations/org-1/members/account-7',
    });

    const items = await itemsOf(loader);

    expect(items[1].getAttribute('href')).toBe('/organizations/org-2/members');
  });

  it('opens the overview when the section is hidden for the other organization', async () => {
    const { loader } = await render({
      items: [
        organization({ role: 'administrator' }),
        organization({ organizationId: 'org-2', name: 'Globex', role: 'member' }),
      ],
      organizationId: 'org-1',
      url: '/organizations/org-1/settings',
    });

    const items = await itemsOf(loader);

    expect(items[1].getAttribute('href')).toBe('/organizations/org-2');
  });

  it('opens the overview from pages outside an organization', async () => {
    const { loader } = await render({
      items: [organization({})],
      organizationId: null,
      url: '/account/profile',
    });

    const items = await itemsOf(loader);

    expect(items[0].getAttribute('href')).toBe('/organizations/org-1');
  });
});
