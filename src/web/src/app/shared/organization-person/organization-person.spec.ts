import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { OrganizationPersonResponse } from '../../api/generated/model';
import { OrganizationPerson } from './organization-person';

describe('OrganizationPerson', () => {
  async function render(person: OrganizationPersonResponse): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(OrganizationPerson);
    fixture.componentRef.setInput('person', person);
    await fixture.whenStable();

    return fixture.nativeElement as HTMLElement;
  }

  it('shows the name and the photo of an active member', async () => {
    const element = await render({
      state: 'active',
      accountId: 'a-1',
      name: 'Ana Barros',
      photoVersion: 'v7',
    });

    expect(element.textContent).toContain('Ana Barros');
    expect(element.querySelector('img')?.getAttribute('src')).toBe('/api/accounts/a-1/photo?v=v7');
  });

  it('shows the initials of an active member without a photo', async () => {
    const element = await render({
      state: 'active',
      accountId: 'a-1',
      name: 'Ana Barros',
      photoVersion: null,
    });

    expect(element.querySelector('img')).toBeNull();
    expect(element.querySelector('[data-initials]')?.getAttribute('data-initials')).toBe('AB');
  });

  it('labels a former member with a neutral placeholder and no photo request', async () => {
    const element = await render({
      state: 'former',
      accountId: null,
      name: null,
      photoVersion: null,
    });

    expect(element.textContent).toContain('Former member');
    expect(element.querySelector('[data-placeholder]')).not.toBeNull();
    expect(element.querySelector('img')).toBeNull();
  });

  it('labels a deleted account', async () => {
    const element = await render({
      state: 'deleted',
      accountId: null,
      name: null,
      photoVersion: null,
    });

    expect(element.textContent).toContain('Deleted account');
    expect(element.querySelector('[data-placeholder]')).not.toBeNull();
  });

  it('never requests a photo for a person that is not active', async () => {
    const element = await render({
      state: 'former',
      accountId: 'a-9',
      name: 'Hidden Name',
      photoVersion: 'v1',
    });

    expect(element.textContent).not.toContain('Hidden Name');
    expect(element.querySelector('img')).toBeNull();
  });
});
