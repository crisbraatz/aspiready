import { ComponentFixture, TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { Avatar } from './avatar';

describe('Avatar', () => {
  async function render(
    inputs: Record<string, unknown>,
  ): Promise<{ fixture: ComponentFixture<Avatar>; element: HTMLElement }> {
    const fixture = TestBed.createComponent(Avatar);

    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }

    await fixture.whenStable();

    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('shows the initials of the first two words without a photo', async () => {
    const { element } = await render({ name: 'Ana Maria Barros' });

    expect(element.querySelector('img')).toBeNull();
    expect(element.querySelector('[data-initials]')?.getAttribute('data-initials')).toBe('AM');
  });

  it('shows a question mark for an unnamed person', async () => {
    const { element } = await render({ name: null });

    expect(element.querySelector('[data-initials]')?.getAttribute('data-initials')).toBe('?');
  });

  it('shows the photo when there is one', async () => {
    const { element } = await render({ name: 'Ana Barros', photoUrl: '/photos/ana.png' });

    expect(element.querySelector('img')?.getAttribute('src')).toBe('/photos/ana.png');
    expect(element.querySelector('[data-initials]')).toBeNull();
  });

  it('falls back to the initials when the photo fails to load', async () => {
    const { fixture, element } = await render({ name: 'Ana Barros', photoUrl: '/photos/ana.png' });

    element.querySelector('img')?.dispatchEvent(new Event('error'));
    await fixture.whenStable();

    expect(element.querySelector('img')).toBeNull();
    expect(element.querySelector('[data-initials]')?.getAttribute('data-initials')).toBe('AB');
  });

  it('tries a new photo after the previous one failed', async () => {
    const { fixture, element } = await render({ name: 'Ana Barros', photoUrl: '/photos/a.png' });
    element.querySelector('img')?.dispatchEvent(new Event('error'));
    await fixture.whenStable();

    fixture.componentRef.setInput('photoUrl', '/photos/b.png');
    await fixture.whenStable();

    expect(element.querySelector('img')?.getAttribute('src')).toBe('/photos/b.png');
  });

  it.each([
    ['small', 'size-8', '32'],
    ['medium', 'size-10', '40'],
    ['large', 'size-16', '64'],
  ])('renders the %s size as %s', async (size, boxClass, pixels) => {
    const withPhoto = await render({ name: 'Ana', photoUrl: '/p.png', size });
    const image = withPhoto.element.querySelector('img');

    expect(image?.className).toContain(boxClass);
    expect(image?.getAttribute('width')).toBe(pixels);

    TestBed.resetTestingModule();
    const tile = (await render({ name: 'Ana', size })).element.querySelector('span');

    expect(tile?.className).toContain(boxClass);
  });

  it('is always round', async () => {
    const { element } = await render({ name: 'Ana' });

    expect(element.querySelector('span')?.className).toContain('rounded-full');
  });

  it('is hidden from assistive technology unless it has a label', async () => {
    const decorative = await render({ name: 'Ana Barros' });
    const tile = decorative.element.querySelector('span');

    expect(tile?.getAttribute('aria-hidden')).toBe('true');
    expect(tile?.getAttribute('role')).toBeNull();

    TestBed.resetTestingModule();
    const labelled = await render({ name: 'Ana Barros', label: 'Ana Barros photo' });
    const labelledTile = labelled.element.querySelector('span');

    expect(labelledTile?.getAttribute('role')).toBe('img');
    expect(labelledTile?.getAttribute('aria-label')).toBe('Ana Barros photo');
    expect(labelledTile?.getAttribute('aria-hidden')).toBeNull();
  });

  it('gives the photo the label as its accessible name', async () => {
    const { element } = await render({ photoUrl: '/p.png', label: 'Ana Barros photo' });

    expect(element.querySelector('img')?.getAttribute('alt')).toBe('Ana Barros photo');
  });
});
