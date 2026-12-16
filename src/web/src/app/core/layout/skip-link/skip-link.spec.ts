import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { SkipLink } from './skip-link';

@Component({
  imports: [SkipLink],
  template: `
    <app-skip-link />
    <button type="button">First control</button>
    <main id="main-content" tabindex="-1">Content</main>
  `,
})
class Host {}

describe('SkipLink', () => {
  async function render(): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(Host);
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();

    return fixture.nativeElement as HTMLElement;
  }

  it('is the first focusable element and is named "Skip to content"', async () => {
    const element = await render();
    const focusable = element.querySelectorAll('a[href], button');

    expect(focusable[0].textContent.trim()).toBe('Skip to content');
    expect(focusable[0].getAttribute('href')).toBe('#main-content');
  });

  it('moves focus to the main region instead of following the hash', async () => {
    const element = await render();
    const link = element.querySelector<HTMLAnchorElement>('a');

    link?.click();

    expect(document.activeElement).toBe(element.querySelector('main'));
  });

  it('is hidden until it receives focus', async () => {
    const element = await render();
    const link = element.querySelector('a');

    expect(link?.classList.contains('sr-only')).toBe(true);
    expect(link?.classList.contains('focus:not-sr-only')).toBe(true);
  });
});
