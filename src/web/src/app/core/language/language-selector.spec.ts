import { Component, LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { HarnessLoader } from '@angular/cdk/testing';
import { MatMenuHarness } from '@angular/material/menu/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { describe, expect, it, vi } from 'vitest';

import { LanguageCode } from './language-code';
import { LanguageMode, LanguageSelector, LanguageVariant } from './language-selector';

@Component({
  imports: [LanguageSelector],
  template: `<app-language-selector
    [mode]="mode"
    [hidden]="hidden"
    [variant]="variant"
    (languageChange)="chosen($event)"
  />`,
})
class SelectorHost {
  mode: LanguageMode = 'multi';
  hidden = false;
  variant: LanguageVariant = 'field';
  readonly chosen = vi.fn<(code: LanguageCode) => void>();
}

describe('LanguageSelector', () => {
  async function render(
    options: {
      mode?: LanguageMode;
      hidden?: boolean;
      variant?: LanguageVariant;
      localeId?: string;
    } = {},
  ): Promise<{ loader: HarnessLoader; host: SelectorHost }> {
    await TestBed.configureTestingModule({
      imports: [SelectorHost],
      providers: [{ provide: LOCALE_ID, useValue: options.localeId ?? 'en' }],
    }).compileComponents();
    const fixture = TestBed.createComponent(SelectorHost);
    fixture.componentInstance.mode = options.mode ?? 'multi';
    fixture.componentInstance.hidden = options.hidden ?? false;
    fixture.componentInstance.variant = options.variant ?? 'field';
    await fixture.whenStable();
    return { loader: TestbedHarnessEnvironment.loader(fixture), host: fixture.componentInstance };
  }

  it('lists the languages by their own names in multi mode', async () => {
    const { loader } = await render();

    const select = await loader.getHarness(MatSelectHarness);
    await select.open();
    const options = await select.getOptions();

    expect(await Promise.all(options.map((option) => option.getText()))).toEqual([
      'English',
      'Português (Brasil)',
      'Español',
    ]);
  });

  it('shows the language of the current locale', async () => {
    const { loader } = await render({ localeId: 'pt' });

    const select = await loader.getHarness(MatSelectHarness);

    expect(await select.getValueText()).toBe('Português (Brasil)');
  });

  it('renders nothing in single mode', async () => {
    const { loader } = await render({ mode: 'single' });

    expect(await loader.getAllHarnesses(MatSelectHarness)).toHaveLength(0);
  });

  it('renders nothing when hidden', async () => {
    const { loader } = await render({ hidden: true });

    expect(await loader.getAllHarnesses(MatSelectHarness)).toHaveLength(0);
  });

  it('emits the chosen language', async () => {
    const { loader, host } = await render();

    const select = await loader.getHarness(MatSelectHarness);
    await select.clickOptions({ text: 'Español' });

    expect(host.chosen).toHaveBeenCalledExactlyOnceWith('es');
  });

  it('does not emit when the current language is chosen again', async () => {
    const { loader, host } = await render();

    const select = await loader.getHarness(MatSelectHarness);
    await select.clickOptions({ text: 'English' });

    expect(host.chosen).not.toHaveBeenCalled();
  });

  describe('menu variant', () => {
    it('shows the current language on a button named after it', async () => {
      const { loader } = await render({ variant: 'menu', localeId: 'es' });

      const menu = await loader.getHarness(MatMenuHarness);

      expect(await menu.getTriggerText()).toContain('Español');
      expect(await loader.getAllHarnesses(MatSelectHarness)).toHaveLength(0);
    });

    it('lists the languages by their own names and marks the current one', async () => {
      const { loader } = await render({ variant: 'menu' });

      const menu = await loader.getHarness(MatMenuHarness);
      await menu.open();
      const items = await menu.getItems();

      expect(await Promise.all(items.map((item) => item.getText()))).toEqual([
        'English',
        'Português (Brasil)',
        'Español',
      ]);
      const hosts = await Promise.all(items.map((item) => item.host()));
      expect(await Promise.all(hosts.map((host) => host.getAttribute('aria-checked')))).toEqual([
        'true',
        'false',
        'false',
      ]);
    });

    it('emits the chosen language and ignores the current one', async () => {
      const { loader, host } = await render({ variant: 'menu' });

      const menu = await loader.getHarness(MatMenuHarness);
      await menu.clickItem({ text: /English/u });

      expect(host.chosen).not.toHaveBeenCalled();

      await menu.clickItem({ text: /Español/u });

      expect(host.chosen).toHaveBeenCalledExactlyOnceWith('es');
    });

    it('renders nothing in single mode', async () => {
      const { loader } = await render({ variant: 'menu', mode: 'single' });

      expect(await loader.getAllHarnesses(MatMenuHarness)).toHaveLength(0);
    });
  });
});
