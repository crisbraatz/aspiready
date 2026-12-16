import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { AccountAppearance } from '../../core/account-preferences/account-appearance';
import { LanguageCode } from '../../core/language/language-code';
import { LanguageMode } from '../../core/language/language-selector';
import { SignedOutControls } from './signed-out-controls';

@Component({
  imports: [SignedOutControls],
  template: `<app-signed-out-controls [mode]="mode()" (languageChange)="changed($event)" />`,
})
class Host {
  readonly mode = signal<LanguageMode>('multi');
  readonly changed = vi.fn<(code: LanguageCode) => void>();
}

describe('SignedOutControls', () => {
  beforeEach(() => {
    save.mockClear();
    localStorage.clear();
  });

  const save = vi.fn(() => Promise.resolve(true));

  async function render(
    mode: LanguageMode,
  ): Promise<{ element: HTMLElement; host: Host; loader: HarnessLoader }> {
    TestBed.configureTestingModule({
      providers: [{ provide: AccountAppearance, useValue: { save } }],
    });
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.mode.set(mode);
    await fixture.whenStable();

    return {
      element: fixture.nativeElement as HTMLElement,
      host: fixture.componentInstance,
      loader: TestbedHarnessEnvironment.loader(fixture),
    };
  }

  it('centers the language selector and the appearance toggle together', async () => {
    const { element } = await render('multi');
    const controls = element.querySelector('app-signed-out-controls');

    expect(controls?.classList.contains('justify-center')).toBe(true);
    expect(controls?.querySelector('app-language-selector mat-select')).not.toBeNull();
    expect(controls?.querySelector('app-appearance-toggle button')).not.toBeNull();
  });

  it('hides the language selector in single mode and keeps the toggle', async () => {
    const { element } = await render('single');

    expect(element.querySelector('mat-select')).toBeNull();
    expect(element.querySelector('app-appearance-toggle button')).not.toBeNull();
  });

  it('changes the appearance on this device only', async () => {
    const { element } = await render('multi');
    const toggle = element.querySelector<HTMLButtonElement>('app-appearance-toggle button');

    toggle?.click();

    expect(save).not.toHaveBeenCalled();
  });

  it('passes the chosen language on', async () => {
    const { host, loader } = await render('multi');

    const select = await loader.getHarness(MatSelectHarness);
    await select.open();
    await select.clickOptions({ text: 'Español' });

    expect(host.changed).toHaveBeenCalledExactlyOnceWith('es');
  });
});
