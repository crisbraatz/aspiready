import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { Appearance } from '../../core/appearance/appearance';
import { PRODUCT_NAME } from '../../core/brand/product-name';
import { GeneralRateLimit } from '../../core/http/general-rate-limit';
import { StepProgress } from '../step-progress/step-progress';
import { AccountPanel } from './account-panel';

@Component({
  imports: [AccountPanel, StepProgress],
  template: `
    <app-account-panel>
      <app-step-progress [current]="1" />
      <h1 panelTitle>Title</h1>
      <p panelBody>Body</p>
      <input aria-label="Field" />
      <button panelActions type="button">Action</button>
      <p panelFooter>Footer</p>
    </app-account-panel>
  `,
})
class PanelHost {}

@Component({
  imports: [AccountPanel],
  template: `
    <app-account-panel>
      <h1 panelTitle>Only title</h1>
    </app-account-panel>
  `,
})
class TitleOnlyHost {}

@Component({
  imports: [AccountPanel],
  template: `
    <app-account-panel [width]="width()">
      <h1 panelTitle>Wide title</h1>
    </app-account-panel>
  `,
})
class WidthHost {
  readonly width = signal<'narrow' | 'wide'>('narrow');
}

describe('AccountPanel', () => {
  it('projects every slot inside the main landmark', async () => {
    await TestBed.configureTestingModule({ imports: [PanelHost] }).compileComponents();
    const fixture = TestBed.createComponent(PanelHost);
    await fixture.whenStable();

    const main = (fixture.nativeElement as HTMLElement).querySelector('main');

    expect(main?.querySelector('app-step-progress')).not.toBeNull();
    expect(main?.querySelector('h1')?.textContent).toBe('Title');
    expect(main?.querySelector('[panelBody]')?.textContent).toBe('Body');
    expect(main?.querySelector('input')).not.toBeNull();
    expect(main?.querySelector('button')?.textContent).toBe('Action');
    expect(main?.textContent).toContain('Footer');
  });

  it('centers the footer under the card', async () => {
    await TestBed.configureTestingModule({ imports: [PanelHost] }).compileComponents();
    const fixture = TestBed.createComponent(PanelHost);
    await fixture.whenStable();

    const footer = (fixture.nativeElement as HTMLElement).querySelector(
      '[panelFooter]',
    )?.parentElement;

    expect(footer?.classList.contains('justify-center')).toBe(true);
  });

  it('renders the logo with its accessible name', async () => {
    await TestBed.configureTestingModule({ imports: [PanelHost] }).compileComponents();
    const fixture = TestBed.createComponent(PanelHost);
    await fixture.whenStable();

    const logo = (fixture.nativeElement as HTMLElement).querySelector('img');

    expect(logo?.getAttribute('alt')).toBe(PRODUCT_NAME.display);
  });

  it.each([
    ['light', 'brand/logo-light.svg'],
    ['dark', 'brand/logo-dark.svg'],
  ] as const)('shows the logo for the %s scheme', async (scheme, source) => {
    await TestBed.configureTestingModule({
      imports: [PanelHost],
      providers: [{ provide: Appearance, useValue: { effective: signal(scheme) } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(PanelHost);
    await fixture.whenStable();

    const logo = (fixture.nativeElement as HTMLElement).querySelector('img');

    expect(logo?.getAttribute('src')).toBe(source);
  });

  it('leaves unused slots empty so they take no space', async () => {
    await TestBed.configureTestingModule({ imports: [TitleOnlyHost] }).compileComponents();
    const fixture = TestBed.createComponent(TitleOnlyHost);
    await fixture.whenStable();

    const empty = (fixture.nativeElement as HTMLElement).querySelectorAll('.empty\\:hidden:empty');

    expect(empty).toHaveLength(3);
  });

  it('keeps the narrow width by default and widens on request', async () => {
    await TestBed.configureTestingModule({ imports: [WidthHost] }).compileComponents();
    const fixture = TestBed.createComponent(WidthHost);
    await fixture.whenStable();
    const main = (fixture.nativeElement as HTMLElement).querySelector('main');

    expect(main?.classList.contains('md:max-w-122')).toBe(true);
    expect(main?.classList.contains('md:max-w-180')).toBe(false);

    fixture.componentInstance.width.set('wide');
    await fixture.whenStable();

    expect(main?.classList.contains('md:max-w-180')).toBe(true);
    expect(main?.classList.contains('md:max-w-122')).toBe(false);
    expect(main?.classList.contains('max-w-118')).toBe(true);
  });

  it('shows the general rate-limit notice between the logo and the card', async () => {
    await TestBed.configureTestingModule({ imports: [PanelHost] }).compileComponents();
    const fixture = TestBed.createComponent(PanelHost);
    await fixture.whenStable();

    TestBed.inject(GeneralRateLimit).report(42);
    await fixture.whenStable();
    const notice = (fixture.nativeElement as HTMLElement).querySelector(
      'app-general-rate-limit-notice',
    );

    expect(notice?.previousElementSibling?.tagName).toBe('APP-BRAND-LOGO');
    expect(notice?.nextElementSibling?.tagName).toBe('SECTION');
    expect(notice?.getAttribute('aria-live')).toBe('polite');
    expect(notice?.textContent).toContain('Too many requests at once');
  });
});
