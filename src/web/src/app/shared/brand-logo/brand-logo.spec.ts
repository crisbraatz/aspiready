import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { Appearance, EffectiveScheme } from '../../core/appearance/appearance';
import { PRODUCT_NAME } from '../../core/brand/product-name';
import { BrandLogo } from './brand-logo';

describe('BrandLogo', () => {
  async function render(scheme: EffectiveScheme): Promise<HTMLImageElement | null> {
    TestBed.configureTestingModule({
      providers: [{ provide: Appearance, useValue: { effective: signal(scheme) } }],
    });
    const fixture = TestBed.createComponent(BrandLogo);
    await fixture.whenStable();

    return (fixture.nativeElement as HTMLElement).querySelector('img');
  }

  it('shows the light logo on the light scheme', async () => {
    const logo = await render('light');

    expect(logo?.getAttribute('src')).toBe('brand/logo-light.svg');
    expect(logo?.getAttribute('alt')).toBe(PRODUCT_NAME.display);
  });

  it('shows the dark logo on the dark scheme', async () => {
    const logo = await render('dark');

    expect(logo?.getAttribute('src')).toBe('brand/logo-dark.svg');
  });
});
