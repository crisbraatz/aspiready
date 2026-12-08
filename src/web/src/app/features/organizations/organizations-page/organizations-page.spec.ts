import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, type MockInstance, vi } from 'vitest';

import { MyOrganizationResponse } from '../../../api/generated/model';
import { LanguagePreference } from '../../../core/language/language-preference';
import { LocalizationSettings } from '../../../core/language/localization-settings';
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
    ...overrides,
  };
}

describe('OrganizationsPage', () => {
  async function render(items: readonly MyOrganizationResponse[] | null): Promise<{
    element: HTMLElement;
    navigate: MockInstance<Router['navigate']>;
    list: ReturnType<typeof vi.fn>;
  }> {
    const list = vi.fn(() => Promise.resolve(items));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: Organizations, useValue: { list } },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage: vi.fn() } },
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

  it('opens Settings for configured organizations and the configuration for the others', async () => {
    const { element } = await render(two);

    const links = Array.from(element.querySelectorAll('li a')).map((link) =>
      link.getAttribute('href'),
    );

    expect(links).toEqual(['/organizations/a/settings', '/organizations/b/configure']);
  });

  it('shows Preparing while the database is not ready', async () => {
    const { element } = await render([
      organization({ needsConfiguration: true, ready: false, status: 'needsConfiguration' }),
      organization({ organizationId: 'c' }),
    ]);

    expect(element.querySelector('li')?.textContent).toContain('Preparing');
  });

  it('goes straight to Settings with a single organization', async () => {
    const { navigate } = await render([organization({})]);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/organizations', 'a', 'settings'], {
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

  it('says so when there is none', async () => {
    const { element } = await render([]);

    expect(element.textContent).toContain("You don't administer any organization yet.");
  });

  it('offers to try again when the list cannot be loaded', async () => {
    const { element, list } = await render(null);

    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      "We can't load your organizations",
    );
    list.mockResolvedValue(two);
    element.querySelector('button')?.click();
    await vi.waitFor(() => {
      expect(element.querySelectorAll('li')).toHaveLength(2);
    });
  });

  it('links back to Security', async () => {
    const { element } = await render(two);

    expect(element.querySelector('header a')?.getAttribute('href')).toBe('/account/security');
  });

  it('ends every row with a chevron that points at the destination', async () => {
    const { element } = await render(two);

    for (const row of Array.from(element.querySelectorAll('li a'))) {
      expect(row.lastElementChild?.tagName.toLowerCase()).toBe('app-icon');
      expect(row.lastElementChild?.classList).toContain('text-muted');
    }
  });

  it('keeps the status pills on one line', async () => {
    const { element } = await render(two);

    const pill = Array.from(element.querySelectorAll('li span')).find(
      (span) => span.textContent.trim() === 'Active',
    );

    expect(pill?.classList).toContain('whitespace-nowrap');
    expect(pill?.classList).toContain('shrink-0');
  });
});
