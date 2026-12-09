import { ComponentFixture, TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { Pager } from './pager';

describe('Pager', () => {
  async function render(
    page: number,
    total: number,
  ): Promise<{ fixture: ComponentFixture<Pager>; element: HTMLElement; emitted: number[] }> {
    const fixture = TestBed.createComponent(Pager);
    fixture.componentRef.setInput('page', page);
    fixture.componentRef.setInput('total', total);
    fixture.componentRef.setInput('pageSize', 20);
    fixture.componentRef.setInput('label', 'Members pages');
    const emitted: number[] = [];
    fixture.componentInstance.pageRequested.subscribe((value) => emitted.push(value));
    await fixture.whenStable();

    return { fixture, element: fixture.nativeElement as HTMLElement, emitted };
  }

  function buttons(element: HTMLElement): HTMLButtonElement[] {
    return Array.from(element.querySelectorAll('button'));
  }

  it('names the navigation and shows the page in a polite status', async () => {
    const { element } = await render(2, 120);

    expect(element.querySelector('nav')?.getAttribute('aria-label')).toBe('Members pages');
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Page 2 of 6');
  });

  it('renders nothing when everything fits on one page', async () => {
    const { element } = await render(1, 20);

    expect(element.querySelector('nav')).toBeNull();
  });

  it('disables Previous on the first page and Next on the last', async () => {
    const first = await render(1, 120);
    const [previous, next] = buttons(first.element);

    expect(previous.getAttribute('aria-disabled')).toBe('true');
    expect(next.getAttribute('aria-disabled')).toBeNull();

    TestBed.resetTestingModule();
    const last = await render(6, 120);
    const [lastPrevious, lastNext] = buttons(last.element);

    expect(lastPrevious.getAttribute('aria-disabled')).toBeNull();
    expect(lastNext.getAttribute('aria-disabled')).toBe('true');
  });

  it('asks for the neighbouring pages', async () => {
    const { element, emitted, fixture } = await render(2, 120);
    const [previous, next] = buttons(element);

    previous.click();
    next.click();
    await fixture.whenStable();

    expect(emitted).toEqual([1, 3]);
  });
});
