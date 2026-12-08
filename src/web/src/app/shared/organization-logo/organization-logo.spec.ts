import { ComponentFixture, TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { organizationInitials } from './organization-initials';
import { OrganizationLogo } from './organization-logo';
import { organizationLogoUrl } from './organization-logo-url';

describe('organizationInitials', () => {
  it.each([
    ['Acme Ltd', 'AL'],
    ['  initial   org  ', 'IO'],
    ['Acme', 'A'],
    ['one two three', 'OT'],
    ['élan vital', 'ÉV'],
    ['', '?'],
    [null, '?'],
  ])('shows %j as %s', (name, expected) => {
    expect(organizationInitials(name)).toBe(expected);
  });
});

describe('organizationLogoUrl', () => {
  it('versions the url so a change gets a new address', () => {
    expect(organizationLogoUrl('0193', 'a/b')).toBe('/api/organizations/0193/logo?v=a%2Fb');
  });
});

describe('OrganizationLogo', () => {
  async function render(
    inputs: Record<string, unknown>,
  ): Promise<{ fixture: ComponentFixture<OrganizationLogo>; element: HTMLElement }> {
    const fixture = TestBed.createComponent(OrganizationLogo);

    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }

    await fixture.whenStable();

    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('shows the versioned image when the organization has a logo', async () => {
    const { element } = await render({ organizationId: '0193', version: 'v1', name: 'Acme Ltd' });

    expect(element.querySelector('img')?.getAttribute('src')).toBe(
      '/api/organizations/0193/logo?v=v1',
    );
    expect(element.textContent.trim()).toBe('');
  });

  it('shows the initials without a logo', async () => {
    const { element } = await render({ organizationId: '0193', version: null, name: 'Acme Ltd' });

    expect(element.querySelector('img')).toBeNull();
    expect(element.textContent.trim()).toBe('AL');
  });

  it('falls back to the initials when the image fails to load', async () => {
    const { fixture, element } = await render({
      organizationId: '0193',
      version: 'v1',
      name: 'Acme Ltd',
    });

    element.querySelector('img')?.dispatchEvent(new Event('error'));
    await fixture.whenStable();

    expect(element.querySelector('img')).toBeNull();
    expect(element.textContent.trim()).toBe('AL');
  });

  it('tries the image again when the version changes', async () => {
    const { fixture, element } = await render({
      organizationId: '0193',
      version: 'v1',
      name: 'Acme Ltd',
    });
    element.querySelector('img')?.dispatchEvent(new Event('error'));
    await fixture.whenStable();

    fixture.componentRef.setInput('version', 'v2');
    await fixture.whenStable();

    expect(element.querySelector('img')?.getAttribute('src')).toBe(
      '/api/organizations/0193/logo?v=v2',
    );
  });

  it('prefers a preview over the stored logo', async () => {
    const { element } = await render({
      organizationId: '0193',
      version: 'v1',
      previewUrl: 'data:image/png;base64,AAAA',
    });

    expect(element.querySelector('img')?.getAttribute('src')).toBe('data:image/png;base64,AAAA');
  });

  it('is hidden from assistive technology unless it has a label', async () => {
    const decorative = await render({ name: 'Acme Ltd' });
    const tile = decorative.element.querySelector('span');

    expect(tile?.getAttribute('aria-hidden')).toBe('true');
    expect(tile?.getAttribute('role')).toBeNull();

    TestBed.resetTestingModule();
    const labelled = await render({ name: 'Acme Ltd', label: 'Acme Ltd logo' });
    const labelledTile = labelled.element.querySelector('span');

    expect(labelledTile?.getAttribute('role')).toBe('img');
    expect(labelledTile?.getAttribute('aria-label')).toBe('Acme Ltd logo');
    expect(labelledTile?.getAttribute('aria-hidden')).toBeNull();
  });

  it('gives the image the label as its accessible name', async () => {
    const { element } = await render({
      organizationId: '0193',
      version: 'v1',
      label: 'Acme Ltd logo',
    });

    expect(element.querySelector('img')?.getAttribute('alt')).toBe('Acme Ltd logo');
  });
});
