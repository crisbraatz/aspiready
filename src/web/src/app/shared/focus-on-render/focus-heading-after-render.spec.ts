import { ApplicationRef, ElementRef, Injector, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { focusHeadingAfterRender } from './focus-heading-after-render';

describe('focusHeadingAfterRender', () => {
  it('focuses the heading after the next render', async () => {
    const heading = document.createElement('h2');
    heading.tabIndex = -1;
    document.body.append(heading);

    focusHeadingAfterRender(TestBed.inject(Injector), signal(new ElementRef(heading)));
    await TestBed.inject(ApplicationRef).whenStable();

    expect(document.activeElement).toBe(heading);
    heading.remove();
  });
});
