import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { describe, expect, it } from 'vitest';

import { Appearance } from '../../appearance/appearance';
import { PRODUCT_NAME } from '../../brand/product-name';
import { CurrentUrl } from '../../navigation/current-url';
import type { NavigationContext } from '../../navigation/navigation-context';
import { OrganizationContext } from '../../navigation/organization-context';
import { provideNavigation } from '../../navigation/provide-navigation';
import { Sidebar } from './sidebar';

const organizationId = 'org-1';

describe('Sidebar', () => {
  const context = signal<NavigationContext>({
    organization: { organizationId, role: 'member' },
    isPlatformAdministrator: false,
  });
  const currentOrganizationId = signal<string | null>(organizationId);
  const url = signal(`/organizations/${organizationId}`);

  async function render(
    inputs: Record<string, unknown> = {},
  ): Promise<{ fixture: ComponentFixture<Sidebar>; element: HTMLElement }> {
    context.set({
      organization: { organizationId, role: 'member' },
      isPlatformAdministrator: false,
    });
    currentOrganizationId.set(organizationId);
    url.set(`/organizations/${organizationId}`);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideNavigation(
          {
            id: 'settings',
            area: 'app',
            label: 'Settings',
            icon: 'settings',
            path: 'settings',
            order: 90,
            visible: (current) => current.organization?.role === 'administrator',
          },
          {
            id: 'members',
            area: 'app',
            label: 'Members',
            icon: 'group',
            path: 'members',
            order: 20,
          },
          { id: 'overview', area: 'app', label: 'Overview', icon: 'home', path: '', order: 10 },
          {
            id: 'platform-organizations',
            area: 'admin',
            label: 'Organizations',
            icon: 'apartment',
            path: 'organizations',
            order: 10,
          },
        ),
        { provide: Appearance, useValue: { effective: signal('light') } },
        {
          provide: OrganizationContext,
          useValue: { navigationOrganizationId: currentOrganizationId, navigationContext: context },
        },
        { provide: CurrentUrl, useValue: { value: url } },
      ],
    });
    const fixture = TestBed.createComponent(Sidebar);

    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }

    await fixture.whenStable();

    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function links(element: HTMLElement): HTMLAnchorElement[] {
    return Array.from(element.querySelectorAll('nav a'));
  }

  it('lists the registered items sorted by order with their organization links', async () => {
    const { element } = await render();

    expect(links(element).map((link) => link.textContent.trim())).toEqual(['Overview', 'Members']);
    expect(links(element).map((link) => link.getAttribute('href'))).toEqual([
      `/organizations/${organizationId}`,
      `/organizations/${organizationId}/members`,
    ]);
  });

  it('shows items restricted to administrators only to administrators', async () => {
    const { fixture, element } = await render();
    context.set({
      organization: { organizationId, role: 'administrator' },
      isPlatformAdministrator: false,
    });
    await fixture.whenStable();

    expect(links(element).map((link) => link.textContent.trim())).toContain('Settings');
  });

  it('marks only the active item with aria-current', async () => {
    const { fixture, element } = await render();
    url.set(`/organizations/${organizationId}/members/account-7`);
    await fixture.whenStable();

    const current = links(element).filter((link) => link.getAttribute('aria-current') === 'page');

    expect(current.map((link) => link.textContent.trim())).toEqual(['Members']);
  });

  it('shows no items without an organization in the app area', async () => {
    const { fixture, element } = await render();
    currentOrganizationId.set(null);
    context.set({ organization: null, isPlatformAdministrator: false });
    await fixture.whenStable();

    expect(links(element)).toEqual([]);
  });

  it('shows the admin items of the admin area', async () => {
    const { element } = await render({ area: 'admin' });

    expect(links(element).map((link) => link.getAttribute('href'))).toEqual([
      '/platform/organizations',
    ]);
  });

  it('names the links with an aria-label and shows no text when collapsed', async () => {
    const { element } = await render({ collapsed: true });

    expect(links(element).map((link) => link.getAttribute('aria-label'))).toEqual([
      'Overview',
      'Members',
    ]);
    expect(links(element).map((link) => link.textContent.trim())).toEqual(['', '']);
    expect(element.querySelector('img, svg[role="img"]')?.getAttribute('aria-label')).toBe(
      PRODUCT_NAME.display,
    );
  });

  it('shows the full logo when expanded and the mark when collapsed', async () => {
    const expanded = await render();

    expect(expanded.element.querySelector('app-brand-logo')).not.toBeNull();
    expect(expanded.element.querySelector('app-brand-mark')).toBeNull();

    TestBed.resetTestingModule();
    const collapsed = await render({ collapsed: true });

    expect(collapsed.element.querySelector('app-brand-mark')).not.toBeNull();
    expect(collapsed.element.querySelector('app-brand-logo')).toBeNull();
  });

  it('offers the collapse button only when collapsible and reports its expanded state', async () => {
    const hidden = await render();

    expect(hidden.element.querySelector('button')).toBeNull();

    TestBed.resetTestingModule();
    const expanded = await render({ collapsible: true });
    const button = expanded.element.querySelector('button');

    expect(button?.textContent.trim()).toBe('Sidebar');
    expect(button?.getAttribute('aria-label')).toBe('Sidebar');
    expect(button?.getAttribute('aria-expanded')).toBe('true');

    expanded.fixture.componentRef.setInput('collapsed', true);
    await expanded.fixture.whenStable();

    expect(button?.textContent.trim()).toBe('');
    expect(button?.getAttribute('aria-label')).toBe('Sidebar');
    expect(button?.getAttribute('aria-expanded')).toBe('false');
  });

  it('reports collapse presses and close presses', async () => {
    const { fixture, element } = await render({ collapsible: true, closable: true });
    let toggles = 0;
    let closes = 0;
    fixture.componentInstance.collapseToggled.subscribe(() => toggles++);
    fixture.componentInstance.closeRequested.subscribe(() => closes++);

    const buttons = Array.from(element.querySelectorAll('button'));
    buttons.find((button) => button.getAttribute('aria-label') === 'Close navigation')?.click();
    buttons.find((button) => button.getAttribute('aria-expanded') !== null)?.click();

    expect({ toggles, closes }).toEqual({ toggles: 1, closes: 1 });
  });
});
