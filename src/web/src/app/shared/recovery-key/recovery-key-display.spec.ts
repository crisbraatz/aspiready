import { Clipboard } from '@angular/cdk/clipboard';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { RecoveryKeyDisplay } from './recovery-key-display';

const recoveryKey = 'AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH';

describe('RecoveryKeyDisplay', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  async function render(copyResult = true): Promise<{
    element: HTMLElement;
    copy: ReturnType<typeof vi.fn>;
    copyButton: () => Promise<MatButtonHarness>;
  }> {
    const copy = vi.fn(() => copyResult);
    TestBed.configureTestingModule({ providers: [{ provide: Clipboard, useValue: { copy } }] });
    const fixture = TestBed.createComponent(RecoveryKeyDisplay);
    fixture.componentRef.setInput('recoveryKey', recoveryKey);
    await fixture.whenStable();
    const loader = TestbedHarnessEnvironment.loader(fixture);

    return {
      element: fixture.nativeElement as HTMLElement,
      copy,
      copyButton: () => loader.getHarness(MatButtonHarness.with({ text: 'Copy' })),
    };
  }

  it('uses the Ink color so a dialog does not grey the key', async () => {
    const { element } = await render();

    expect(element.querySelector('[role="group"]')?.classList).toContain('text-on-surface');
  });

  it('shows the key in eight groups of four with an accessible name', async () => {
    const { element } = await render();

    const group = element.querySelector('[role="group"]');
    const groups = Array.from(group?.querySelectorAll('span') ?? []).map(
      (span) => span.textContent,
    );

    expect(groups).toEqual(['AAAA', 'BBBB', 'CCCC', 'DDDD', 'EEEE', 'FFFF', 'GGGG', 'HHHH']);
    expect(group?.getAttribute('aria-label')).toBe(`Your recovery key: ${groups.join(', ')}`);
  });

  it('hides the visual groups from assistive technology', async () => {
    const { element } = await render();

    const spans = Array.from(element.querySelectorAll('[role="group"] span'));

    expect(spans.every((span) => span.getAttribute('aria-hidden') === 'true')).toBe(true);
  });

  it('uses the monospace face for the key', async () => {
    const { element } = await render();

    expect(element.querySelector('[role="group"]')?.classList).toContain('font-mono');
  });

  it('copies the whole key and announces Copied politely, then clears it', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const { element, copy, copyButton } = await render();
    const live = element.querySelector('[aria-live="polite"]');

    await (await copyButton()).click();

    expect(copy).toHaveBeenCalledExactlyOnceWith(recoveryKey);
    expect(live?.textContent.trim()).toBe('Copied');
    await vi.advanceTimersByTimeAsync(3000);
    expect(live?.textContent.trim()).toBe('');
  });

  it('says nothing when the copy fails', async () => {
    const { element, copyButton } = await render(false);

    await (await copyButton()).click();

    expect(element.querySelector('[aria-live="polite"]')?.textContent.trim()).toBe('');
  });
});
