import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { ReadyPeak } from './ready-peak';

describe('ReadyPeak', () => {
  function render(): HTMLElement {
    const fixture = TestBed.createComponent(ReadyPeak);
    fixture.detectChanges();

    return fixture.nativeElement as HTMLElement;
  }

  it('is decorative: hidden from assistive technology and without text', () => {
    const element = render();

    expect(element.getAttribute('aria-hidden')).toBe('true');
    expect(element.textContent.trim()).toBe('');
    expect(element.querySelector('button, a, input')).toBeNull();
  });

  it('draws the check on its first appearance only', () => {
    const first = render();
    const second = render();

    expect(first.classList.contains('drawing')).toBe(true);
    expect(second.classList.contains('drawing')).toBe(false);
  });

  it('keeps the check as a single stroke path of unit length', () => {
    const check = render().querySelector('path.peak-check');

    expect(check?.getAttribute('pathLength')).toBe('1');
  });

  it('frames a miniature of the app shell with a sidebar, a top bar and two cards', () => {
    const element = render();

    expect(element.querySelector('.mockup .mockup-sidebar')).not.toBeNull();
    expect(element.querySelector('.mockup .mockup-top-bar')).not.toBeNull();
    expect(element.querySelectorAll('.mockup-card')).toHaveLength(2);
  });
});
