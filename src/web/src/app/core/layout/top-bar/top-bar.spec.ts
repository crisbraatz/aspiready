import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { TopBar } from './top-bar';

@Component({
  imports: [TopBar],
  template: `
    <app-top-bar
      [showMenuButton]="showMenuButton()"
      [menuExpanded]="expanded()"
      (menuRequested)="requests.set(requests() + 1)"
    >
      <span topBarStart>Start slot</span>
      <span topBarEnd>End slot</span>
    </app-top-bar>
  `,
})
class Host {
  readonly showMenuButton = signal(true);
  readonly expanded = signal(false);
  readonly requests = signal(0);
}

describe('TopBar', () => {
  async function render() {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();

    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('is a 64 px banner with its slots', async () => {
    const { element } = await render();

    expect(element.querySelector('header')?.classList.contains('h-16')).toBe(true);
    expect(element.textContent).toContain('Start slot');
    expect(element.textContent).toContain('End slot');
  });

  it('offers the menu button with its expanded state and reports presses', async () => {
    const { fixture, element } = await render();
    const button = element.querySelector('button');

    expect(button?.getAttribute('aria-label')).toBe('Open navigation');
    expect(button?.getAttribute('aria-expanded')).toBe('false');

    fixture.componentInstance.expanded.set(true);
    await fixture.whenStable();
    button?.click();

    expect(button?.getAttribute('aria-expanded')).toBe('true');
    expect(fixture.componentInstance.requests()).toBe(1);
  });

  it('hides the menu button when the sidebar is always visible', async () => {
    const { fixture, element } = await render();

    fixture.componentInstance.showMenuButton.set(false);
    await fixture.whenStable();

    expect(element.querySelector('button')).toBeNull();
  });
});
