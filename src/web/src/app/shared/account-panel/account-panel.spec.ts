import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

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

  it('renders the logo with its accessible name', async () => {
    await TestBed.configureTestingModule({ imports: [PanelHost] }).compileComponents();
    const fixture = TestBed.createComponent(PanelHost);
    await fixture.whenStable();

    const logo = (fixture.nativeElement as HTMLElement).querySelector('img');

    expect(logo?.getAttribute('alt')).toBe('aspiready');
  });

  it('leaves unused slots empty so they take no space', async () => {
    await TestBed.configureTestingModule({ imports: [TitleOnlyHost] }).compileComponents();
    const fixture = TestBed.createComponent(TitleOnlyHost);
    await fixture.whenStable();

    const empty = (fixture.nativeElement as HTMLElement).querySelectorAll('.empty\\:hidden:empty');

    expect(empty).toHaveLength(3);
  });
});
