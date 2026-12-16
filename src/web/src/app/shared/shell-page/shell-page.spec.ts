import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { ShellPage, ShellPageWidth } from './shell-page';

@Component({
  imports: [ShellPage],
  template: `
    <app-shell-page [width]="width()" [card]="card()">
      <h1 shellPageTitle>Title</h1>
      <button shellPageAction type="button">Action</button>
      <p>Content</p>
    </app-shell-page>
  `,
})
class FullHost {
  readonly width = signal<ShellPageWidth>('table');
  readonly card = signal(true);
}

@Component({
  imports: [ShellPage],
  template: `
    <app-shell-page>
      <p>Content</p>
    </app-shell-page>
  `,
})
class ContentOnlyHost {}

describe('ShellPage', () => {
  it('projects the title, the action and the content without a landmark of its own', async () => {
    await TestBed.configureTestingModule({ imports: [FullHost] }).compileComponents();
    const fixture = TestBed.createComponent(FullHost);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('h1')?.textContent).toBe('Title');
    expect(element.querySelector('button')?.textContent).toBe('Action');
    expect(element.querySelector('section')?.textContent).toContain('Content');
    expect(element.querySelector('main')).toBeNull();
  });

  it('keeps the content in a card by default and drops the card on request', async () => {
    await TestBed.configureTestingModule({ imports: [FullHost] }).compileComponents();
    const fixture = TestBed.createComponent(FullHost);
    await fixture.whenStable();
    const section = (fixture.nativeElement as HTMLElement).querySelector('section');

    expect(section?.classList.contains('rounded-card')).toBe(true);

    fixture.componentInstance.card.set(false);
    await fixture.whenStable();

    expect(section?.classList.contains('rounded-card')).toBe(false);
  });

  it('follows the requested width', async () => {
    await TestBed.configureTestingModule({ imports: [FullHost] }).compileComponents();
    const fixture = TestBed.createComponent(FullHost);
    await fixture.whenStable();
    const frame = (fixture.nativeElement as HTMLElement).querySelector('app-shell-page > div');

    expect(frame?.classList.contains('max-w-240')).toBe(true);

    fixture.componentInstance.width.set('wide');
    await fixture.whenStable();

    expect(frame?.classList.contains('max-w-180')).toBe(true);
    expect(frame?.classList.contains('max-w-240')).toBe(false);
  });

  it('leaves unused title and action slots empty so they take no space', async () => {
    await TestBed.configureTestingModule({ imports: [ContentOnlyHost] }).compileComponents();
    const fixture = TestBed.createComponent(ContentOnlyHost);
    await fixture.whenStable();

    const empty = (fixture.nativeElement as HTMLElement).querySelectorAll('.empty\\:hidden:empty');

    expect(empty).toHaveLength(2);
  });
});
