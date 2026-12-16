import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';

import { MyOrganizationResponse } from '../../../../api/generated/model';
import { OrganizationAccessNotice } from '../../organization-access-notice';
import { OrganizationSetupNotice } from '../../organization-setup-notice';
import { Organizations } from '../../organizations';
import { OrganizationOverviewPage } from './organization-overview-page';

const organizationId = '0b9d1c6e-5f0e-4d57-9a8c-2f6a1c3d4e5f';

function organization(overrides: Partial<MyOrganizationResponse> = {}): MyOrganizationResponse {
  return {
    organizationId,
    name: 'Acme Ltd',
    status: 'active',
    logoVersion: 'v1',
    needsConfiguration: false,
    ready: true,
    role: 'member',
    ...overrides,
  };
}

describe('OrganizationOverviewPage', () => {
  const leave = vi.fn(() => Promise.resolve());

  async function render(
    items: readonly MyOrganizationResponse[] | null,
    configured = false,
  ): Promise<{ element: HTMLElement; list: ReturnType<typeof vi.fn> }> {
    const list = vi.fn(() => Promise.resolve(items));
    const setupNotice = new OrganizationSetupNotice();

    if (configured) {
      setupNotice.announce();
    }

    leave.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: new Map([['organizationId', organizationId]]) } },
        },
        { provide: Organizations, useValue: { list } },
        { provide: OrganizationAccessNotice, useValue: { leave } },
        { provide: OrganizationSetupNotice, useValue: setupNotice },
      ],
    });
    const fixture = TestBed.createComponent(OrganizationOverviewPage);
    await fixture.whenStable();

    return { element: fixture.nativeElement as HTMLElement, list };
  }

  it('titles the page with the organization name next to its logo', async () => {
    const { element } = await render([organization()]);

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Acme Ltd');
    expect(element.querySelector('img')?.getAttribute('src')).toBe(
      `/api/organizations/${organizationId}/logo?v=v1`,
    );
  });

  it('shows one empty-state card that explains the page', async () => {
    const { element } = await render([organization()]);
    const cards = element.querySelectorAll('section.rounded-card');

    expect(cards).toHaveLength(1);
    expect(cards[0].querySelector('h2')?.textContent.trim()).toBe('Nothing here yet');
    expect(cards[0].textContent).toContain('This is the home of Acme Ltd.');
  });

  it('shows the configured notice once when it was announced', async () => {
    const { element } = await render([organization()], true);

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Organization configured.',
    );
  });

  it('shows no notice by default', async () => {
    const { element } = await render([organization()]);

    expect(element.querySelector('[role="status"]')).toBeNull();
  });

  it('returns to My organizations with the access notice when the organization is not listed', async () => {
    await render([organization({ organizationId: 'another' })]);

    expect(leave).toHaveBeenCalledOnce();
  });

  it('offers to try again when the organizations cannot be loaded', async () => {
    const { element, list } = await render(null);

    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't load this organization");
    list.mockResolvedValue([organization()]);
    element.querySelector('button')?.click();
    await vi.waitFor(() => {
      expect(element.querySelector('h1')?.textContent.trim()).toBe('Acme Ltd');
    });
  });

  it('has no landmark and no language selector of its own', async () => {
    const { element } = await render([organization()]);

    expect(element.querySelector('main')).toBeNull();
    expect(element.querySelector('app-language-selector')).toBeNull();
  });
});
