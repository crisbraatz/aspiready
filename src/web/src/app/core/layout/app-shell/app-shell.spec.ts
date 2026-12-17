import { BreakpointObserver } from '@angular/cdk/layout';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { BehaviorSubject } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';

import { Appearance } from '../../appearance/appearance';
import { GeneralRateLimit } from '../../http/general-rate-limit';
import { CurrentAccount } from '../../session/current-account';
import { MyOrganizations } from '../../session/my-organizations';
import { provideNavigation } from '../../navigation/provide-navigation';
import { AppShell } from './app-shell';

@Component({ template: '<h1>Page content</h1>' })
class PageStub {}

describe('AppShell', () => {
  const load = vi.fn(() => Promise.resolve());
  const select = vi.fn();
  const find = vi.fn<(organizationId: string | null) => object | null>(() => null);

  async function render(desktop: boolean) {
    const matches = new BehaviorSubject({ matches: desktop });
    load.mockClear();
    find.mockReset();
    find.mockReturnValue(null);
    localStorage.removeItem('aspiready-organization');
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          {
            path: '',
            component: AppShell,
            children: [
              { path: 'organizations/:organizationId', component: PageStub },
              { path: 'account', component: PageStub },
            ],
          },
        ]),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideNavigation({
          id: 'overview',
          area: 'app',
          label: 'Overview',
          icon: 'home',
          path: '',
          order: 10,
        }),
        {
          provide: BreakpointObserver,
          useValue: { observe: () => matches, isMatched: () => matches.value.matches },
        },
        {
          provide: Appearance,
          useValue: { effective: signal('light'), choice: signal('System'), select },
        },
        {
          provide: CurrentAccount,
          useValue: {
            load,
            name: signal('Ada Lovelace'),
            email: signal('ada@example.com'),
            accountId: signal('account-1'),
            photoVersion: signal(null),
            isPlatformAdministrator: signal(false),
          },
        },
        { provide: MyOrganizations, useValue: { load, items: signal(null), find } },
      ],
    });
    const harness = await RouterTestingHarness.create('/organizations/org-1');
    await harness.fixture.whenStable();

    const element = harness.fixture.nativeElement as HTMLElement;

    return { harness, element, matches, fixture: harness.fixture as ComponentFixture<unknown> };
  }

  function isDrawerOpen(element: HTMLElement): boolean {
    return element.querySelector('mat-sidenav')?.classList.contains('mat-drawer-opened') ?? false;
  }

  it('renders the skip link first, then the page inside the main region', async () => {
    const { element } = await render(true);
    const firstFocusable = element.querySelector('a[href], button');
    const main = element.querySelector('main');

    expect(firstFocusable?.textContent.trim()).toBe('Skip to content');
    expect(main?.id).toBe('main-content');
    expect(main?.getAttribute('tabindex')).toBe('-1');
    expect(main?.textContent).toContain('Page content');
  });

  it('shows the general rate-limit notice first in the main region', async () => {
    const { element, fixture } = await render(true);
    const main = element.querySelector('main');

    TestBed.inject(GeneralRateLimit).report(42);
    await fixture.whenStable();

    expect(main?.firstElementChild?.tagName).toBe('APP-GENERAL-RATE-LIMIT-NOTICE');
    expect(main?.firstElementChild?.getAttribute('aria-live')).toBe('polite');
    expect(main?.firstElementChild?.textContent).toContain('Too many requests at once');
  });

  it('puts the organization switcher, appearance toggle and account menu in the top bar', async () => {
    const { element } = await render(true);
    const header = element.querySelector('header');

    expect(header?.querySelector('app-organization-switcher')).not.toBeNull();
    expect(header?.querySelector('button[aria-label^="Appearance:"]')).not.toBeNull();
    expect(header?.querySelector('button[aria-label="Account menu"]')).not.toBeNull();
  });

  it('keeps every top bar control in the drawer layout', async () => {
    const { element } = await render(false);
    const header = element.querySelector('header');

    expect(header?.querySelector('button[aria-label="Open navigation"]')).not.toBeNull();
    expect(header?.querySelector('button[aria-label^="Appearance:"]')).not.toBeNull();
    expect(header?.querySelector('button[aria-label="Account menu"]')).not.toBeNull();
  });

  it('remembers the organization of the route once it is in the loaded list', async () => {
    const organizationId = '0193c0de-0000-7000-8000-000000000009';
    const { harness } = await render(true);

    expect(localStorage.getItem('aspiready-organization')).toBeNull();

    find.mockImplementation((id) => (id === organizationId ? { organizationId } : null));
    await harness.navigateByUrl(`/organizations/${organizationId}`);
    await harness.fixture.whenStable();

    expect(localStorage.getItem('aspiready-organization')).toBe(organizationId);
  });

  it('does not remember an organization that is not in the list', async () => {
    const { harness } = await render(true);

    await harness.navigateByUrl('/organizations/0193c0de-0000-7000-8000-000000000008');
    await harness.fixture.whenStable();

    expect(localStorage.getItem('aspiready-organization')).toBeNull();
  });

  it('loads the current account and the organizations once for the shell', async () => {
    await render(true);

    expect(load).toHaveBeenCalledTimes(2);
  });

  it('shows a 264 px sidebar at 1024 px and wider, without a menu button', async () => {
    const { element } = await render(true);

    expect(element.querySelector('aside')?.classList.contains('w-66')).toBe(true);
    expect(element.querySelector('aside nav')).not.toBeNull();
    expect(element.querySelector('button[aria-label="Open navigation"]')).toBeNull();
  });

  it('collapses to 76 px, keeps the choice and expands again', async () => {
    const { element, fixture } = await render(true);
    const toggle = (): HTMLButtonElement | null =>
      element.querySelector('aside button[aria-expanded]');

    toggle()?.click();
    await fixture.whenStable();

    expect(element.querySelector('aside')?.classList.contains('w-19')).toBe(true);
    expect(toggle()?.getAttribute('aria-expanded')).toBe('false');
    expect(localStorage.getItem('aspiready-sidebar')).toBe('collapsed');

    toggle()?.click();
    await fixture.whenStable();

    expect(element.querySelector('aside')?.classList.contains('w-66')).toBe(true);
    expect(localStorage.getItem('aspiready-sidebar')).toBe('expanded');
  });

  it('starts collapsed when the stored choice is collapsed', async () => {
    localStorage.setItem('aspiready-sidebar', 'collapsed');

    const { element } = await render(true);

    expect(element.querySelector('aside')?.classList.contains('w-19')).toBe(true);
  });

  it('keeps the sidebar out of the page below 1024 px and opens it as a modal drawer', async () => {
    const { element, fixture } = await render(false);
    const menu = element.querySelector<HTMLButtonElement>('button[aria-label="Open navigation"]');

    expect(element.querySelector('aside')).toBeNull();
    expect(element.querySelector('mat-sidenav nav')).not.toBeNull();
    expect(menu?.getAttribute('aria-expanded')).toBe('false');

    menu?.click();
    await fixture.whenStable();

    expect(menu?.getAttribute('aria-expanded')).toBe('true');
    expect(isDrawerOpen(element)).toBe(true);
    expect(element.querySelector('mat-sidenav')?.getAttribute('aria-label')).toBe('Navigation');
  });

  it('closes the drawer with its close button', async () => {
    const { element, fixture } = await render(false);
    element.querySelector<HTMLButtonElement>('button[aria-label="Open navigation"]')?.click();
    await fixture.whenStable();

    element.querySelector<HTMLButtonElement>('button[aria-label="Close navigation"]')?.click();
    await fixture.whenStable();

    expect(isDrawerOpen(element)).toBe(false);
  });

  it('closes the drawer when the navigation ends', async () => {
    const { element, fixture } = await render(false);
    element.querySelector<HTMLButtonElement>('button[aria-label="Open navigation"]')?.click();
    await fixture.whenStable();

    await TestBed.inject(Router).navigateByUrl('/account');
    await fixture.whenStable();

    expect(isDrawerOpen(element)).toBe(false);
  });

  it('closes the drawer when the window grows to the desktop layout', async () => {
    const { element, fixture, matches } = await render(false);
    element.querySelector<HTMLButtonElement>('button[aria-label="Open navigation"]')?.click();
    await fixture.whenStable();

    matches.next({ matches: true });
    await fixture.whenStable();

    expect(element.querySelector('aside')).not.toBeNull();
    expect(isDrawerOpen(element)).toBe(false);
  });
});
