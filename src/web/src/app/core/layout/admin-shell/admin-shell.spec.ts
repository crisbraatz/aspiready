import { BreakpointObserver } from '@angular/cdk/layout';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { BehaviorSubject } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';

import { Appearance } from '../../appearance/appearance';
import { GeneralRateLimit } from '../../http/general-rate-limit';
import { provideNavigation } from '../../navigation/provide-navigation';
import { SignedInDestination } from '../../navigation/signed-in-destination';
import { CurrentAccount } from '../../session/current-account';
import { MyOrganizations } from '../../session/my-organizations';
import { AdminShell } from './admin-shell';

@Component({ template: '<h1>Page content</h1>' })
class PageStub {}

describe('AdminShell', () => {
  const load = vi.fn(() => Promise.resolve());

  async function render(desktop: boolean, appHome = '/organizations/org-1') {
    const matches = new BehaviorSubject({ matches: desktop });
    load.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          {
            path: 'platform',
            component: AdminShell,
            children: [
              { path: 'organizations', component: PageStub },
              { path: 'accounts/:accountId', component: PageStub },
            ],
          },
        ]),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideNavigation(
          {
            id: 'platform-organizations',
            area: 'admin',
            label: 'Organizations',
            icon: 'apartment',
            path: 'organizations',
            order: 10,
          },
          {
            id: 'platform-accounts',
            area: 'admin',
            label: 'Accounts',
            icon: 'manageAccounts',
            path: 'accounts',
            order: 20,
            matches: ['accounts/'],
          },
          {
            id: 'organization-overview',
            area: 'app',
            label: 'Overview',
            icon: 'home',
            path: '',
            order: 10,
          },
        ),
        {
          provide: BreakpointObserver,
          useValue: { observe: () => matches, isMatched: () => matches.value.matches },
        },
        {
          provide: Appearance,
          useValue: { effective: signal('light'), choice: signal('System'), select: vi.fn() },
        },
        { provide: SignedInDestination, useValue: { appHome: () => Promise.resolve(appHome) } },
        {
          provide: CurrentAccount,
          useValue: {
            load,
            name: signal('Ada Lovelace'),
            email: signal('ada@example.com'),
            accountId: signal('account-1'),
            photoVersion: signal(null),
            isPlatformAdministrator: signal(true),
          },
        },
        { provide: MyOrganizations, useValue: { load, items: signal(null), find: () => null } },
      ],
    });
    const harness = await RouterTestingHarness.create('/platform/organizations');
    await harness.fixture.whenStable();

    return { harness, element: harness.fixture.nativeElement as HTMLElement };
  }

  it('renders the skip link first, then the page inside the only main region', async () => {
    const { element } = await render(true);

    expect(element.querySelector('a[href], button')?.textContent.trim()).toBe('Skip to content');
    expect(element.querySelectorAll('main')).toHaveLength(1);
    expect(element.querySelector('main#main-content')?.textContent).toContain('Page content');
  });

  it('shows the general rate-limit notice first in the main region', async () => {
    const { harness, element } = await render(true);

    TestBed.inject(GeneralRateLimit).report(42);
    await harness.fixture.whenStable();
    const main = element.querySelector('main');

    expect(main?.firstElementChild?.tagName).toBe('APP-GENERAL-RATE-LIMIT-NOTICE');
    expect(main?.firstElementChild?.getAttribute('aria-live')).toBe('polite');
    expect(main?.firstElementChild?.textContent).toContain('Too many requests at once');
  });

  it('marks the area with the Platform admin badge and a Plum line under the top bar', async () => {
    const { element } = await render(true);
    const header = element.querySelector('header');
    const line = element.querySelector('[aria-hidden="true"].bg-secondary.h-0\\.5');

    expect(header?.textContent).toContain('Platform admin');
    expect(line).not.toBeNull();
    expect(header?.parentElement?.nextElementSibling).toBe(line);
  });

  it('leaves the organization switcher and the language selector out', async () => {
    const { element } = await render(true);

    expect(element.querySelector('app-organization-switcher')).toBeNull();
    expect(element.querySelector('app-language-selector')).toBeNull();
  });

  it('keeps the appearance toggle and the account menu in the top bar', async () => {
    const { element } = await render(true);
    const header = element.querySelector('header');

    expect(header?.querySelector('button[aria-label^="Appearance:"]')).not.toBeNull();
    expect(header?.querySelector('button[aria-label="Account menu"]')).not.toBeNull();
  });

  it('links Back to app to the last used organization or the list', async () => {
    const { element } = await render(true, '/organizations/org-1');
    const back = element.querySelector('header a');

    expect(back?.textContent.trim()).toBe('Back to app');
    expect(back?.getAttribute('href')).toBe('/organizations/org-1');
  });

  it('keeps the Back to app name for assistive technology below 768 px', async () => {
    const { element } = await render(false);
    const label = element.querySelector('header a span');

    expect(label?.textContent.trim()).toBe('Back to app');
    expect(label?.classList.contains('max-md:sr-only')).toBe(true);
  });

  it('lists the admin items of the registry and none of the app items', async () => {
    const { element } = await render(true);
    const links = Array.from(element.querySelectorAll('aside nav a')).map((link) => [
      link.textContent.trim(),
      link.getAttribute('href'),
    ]);

    expect(links).toEqual([
      ['Organizations', '/platform/organizations'],
      ['Accounts', '/platform/accounts'],
    ]);
    expect(element.querySelector('aside nav a[aria-current="page"]')?.textContent.trim()).toBe(
      'Organizations',
    );
  });

  it('keeps Accounts active on an account detail page', async () => {
    const { harness, element } = await render(true);

    await harness.navigateByUrl('/platform/accounts/a-1');
    await harness.fixture.whenStable();

    expect(element.querySelector('aside nav a[aria-current="page"]')?.textContent.trim()).toBe(
      'Accounts',
    );
  });
});
