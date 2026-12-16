import { ComponentFixture, TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { AccountAppearance } from '../../core/account-preferences/account-appearance';
import { Appearance } from '../../core/appearance/appearance';
import { AppearanceToggle } from './appearance-toggle';

function fail(message: string): never {
  throw new Error(message);
}

describe('AppearanceToggle', () => {
  const save = vi.fn(() => Promise.resolve(true));

  beforeEach(() => {
    save.mockClear();
    localStorage.clear();
  });

  async function render(saveOnAccount: boolean): Promise<{
    fixture: ComponentFixture<AppearanceToggle>;
    button: HTMLButtonElement;
  }> {
    TestBed.configureTestingModule({
      providers: [{ provide: AccountAppearance, useValue: { save } }],
    });
    const fixture = TestBed.createComponent(AppearanceToggle);
    fixture.componentRef.setInput('saveOnAccount', saveOnAccount);
    await fixture.whenStable();

    return {
      fixture,
      button:
        (fixture.nativeElement as HTMLElement).querySelector('button') ??
        fail('The toggle did not render a button.'),
    };
  }

  it('names the current and the next choice', async () => {
    const { button } = await render(false);

    expect(button.getAttribute('aria-label')).toBe('Appearance: System. Switch to Light.');
  });

  it('cycles System, Light, Dark and back, naming each step and applying it live', async () => {
    const { fixture, button } = await render(false);
    const appearance = TestBed.inject(Appearance);
    const seen: string[] = [];

    for (let step = 0; step < 4; step++) {
      button.click();
      await fixture.whenStable();
      seen.push(`${appearance.choice()} | ${button.getAttribute('aria-label') ?? ''}`);
    }

    expect(seen).toEqual([
      'Light | Appearance: Light. Switch to Dark.',
      'Dark | Appearance: Dark. Switch to System.',
      'System | Appearance: System. Switch to Light.',
      'Light | Appearance: Light. Switch to Dark.',
    ]);
    expect(localStorage.getItem('aspiready-appearance')).toBe('Light');
  });

  it('shows an icon for each choice', async () => {
    const { fixture, button } = await render(false);
    const paths: string[] = [];

    for (let step = 0; step < 3; step++) {
      paths.push(button.querySelector('path')?.getAttribute('d') ?? '');
      button.click();
      await fixture.whenStable();
    }

    expect(new Set(paths).size).toBe(3);
  });

  it('announces the new state politely', async () => {
    const { fixture, button } = await render(false);

    button.click();
    await fixture.whenStable();

    const status = (fixture.nativeElement as HTMLElement).querySelector('[role="status"]');

    expect(status?.textContent).toBe('Appearance: Light. Switch to Dark.');
  });

  it('saves each choice on the account when asked to', async () => {
    const { fixture, button } = await render(true);

    button.click();
    await fixture.whenStable();
    button.click();
    await fixture.whenStable();

    expect(save.mock.calls).toEqual([
      ['Light', 'System'],
      ['Dark', 'Light'],
    ]);
  });

  it('keeps the choice local when not asked to save', async () => {
    const { button } = await render(false);

    button.click();

    expect(save).not.toHaveBeenCalled();
  });

  it('keeps the local choice when the account call fails', async () => {
    save.mockResolvedValueOnce(false);
    const { fixture, button } = await render(true);

    button.click();
    await fixture.whenStable();

    expect(TestBed.inject(Appearance).choice()).toBe('Light');
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')).toBeNull();
  });
});
