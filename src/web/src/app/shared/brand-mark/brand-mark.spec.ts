import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { PRODUCT_NAME } from '../../core/brand/product-name';
import { BrandMark } from './brand-mark';

describe('BrandMark', () => {
  it('draws the A and its check with the scheme colors and names the brand', async () => {
    const fixture = TestBed.createComponent(BrandMark);
    await fixture.whenStable();

    const svg = (fixture.nativeElement as HTMLElement).querySelector('svg');
    const paths = Array.from(svg?.querySelectorAll('path') ?? []);

    expect(svg?.getAttribute('aria-label')).toBe(PRODUCT_NAME.display);
    expect(paths.map((path) => path.getAttribute('class'))).toEqual([
      'fill-on-surface',
      'fill-primary',
    ]);
  });
});
