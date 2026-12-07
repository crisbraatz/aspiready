import { Clipboard } from '@angular/cdk/clipboard';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatCheckboxHarness } from '@angular/material/checkbox/testing';
import { describe, expect, it, vi } from 'vitest';

import { RecoveryKeySave } from './recovery-key-save';

const recoveryKey = 'AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH';

@Component({
  imports: [RecoveryKeySave],
  template: `
    <app-recovery-key-save
      [recoveryKey]="key()"
      [failure]="failure()"
      [submitting]="submitting()"
      (continued)="continued()"
    >
      <p>Body text</p>
    </app-recovery-key-save>
  `,
})
class Host {
  readonly key = signal<string | null>(recoveryKey);
  readonly failure = signal<string | null>(null);
  readonly submitting = signal(false);
  readonly continued = vi.fn();
}

describe('RecoveryKeySave', () => {
  async function render(): Promise<{
    host: Host;
    element: HTMLElement;
    loader: ReturnType<typeof TestbedHarnessEnvironment.loader>;
  }> {
    TestBed.configureTestingModule({
      providers: [{ provide: Clipboard, useValue: { copy: () => true } }],
    });
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();

    return {
      host: fixture.componentInstance,
      element: fixture.nativeElement as HTMLElement,
      loader: TestbedHarnessEnvironment.loader(fixture),
    };
  }

  it('shows the projected text, the key and a checkbox, and keeps Continue disabled until it is checked', async () => {
    const { element, loader } = await render();

    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Continue' }));

    expect(element.textContent).toContain('Body text');
    expect(element.querySelector('app-recovery-key-display')).not.toBeNull();
    expect(await button.isDisabled()).toBe(true);
  });

  it('emits when Continue is used after the key was saved', async () => {
    const { host, loader } = await render();

    await (await loader.getHarness(MatCheckboxHarness)).check();
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Continue' }))).click();

    expect(host.continued).toHaveBeenCalledOnce();
  });

  it('disables Continue while it is submitting', async () => {
    const { host, loader } = await render();
    await (await loader.getHarness(MatCheckboxHarness)).check();

    host.submitting.set(true);

    expect(
      await (await loader.getHarness(MatButtonHarness.with({ text: 'Continue' }))).isDisabled(),
    ).toBe(true);
  });

  it('announces a failure', async () => {
    const { host, element } = await render();

    host.failure.set('Something failed');
    TestBed.tick();

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe('Something failed');
  });

  it('offers only Continue when there is no key', async () => {
    const { host, element, loader } = await render();

    host.key.set(null);
    TestBed.tick();
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Continue' }));

    expect(element.querySelector('app-recovery-key-display')).toBeNull();
    expect(element.querySelector('mat-checkbox')).toBeNull();
    expect(await button.isDisabled()).toBe(false);
  });
});
