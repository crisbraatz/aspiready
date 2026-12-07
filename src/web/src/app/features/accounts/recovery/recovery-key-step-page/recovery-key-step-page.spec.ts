import { Clipboard } from '@angular/cdk/clipboard';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatCheckboxHarness } from '@angular/material/checkbox/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, type MockInstance, vi } from 'vitest';

import { ProblemCode } from '../../../../core/http/problem-messages';
import { Recovery } from '../recovery';
import { RecoveryKeyStepPage } from './recovery-key-step-page';

const recoveryKey = 'AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH';

describe('RecoveryKeyStepPage', () => {
  const clearRecoveryKey = vi.fn<() => void>();

  async function render(
    key: string | null,
    options: {
      acknowledge?: () => Promise<boolean>;
      problemCode?: ProblemCode;
      withTotp?: boolean;
    } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    fixture: ComponentFixture<RecoveryKeyStepPage>;
    navigate: MockInstance<Router['navigate']>;
  }> {
    clearRecoveryKey.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: Recovery,
          useValue: {
            recoveryKey: signal(key),
            completedWithTotp: () => options.withTotp ?? false,
            acknowledgeRecoveryKey: options.acknowledge ?? (() => Promise.resolve(true)),
            clearRecoveryKey,
            problemCode: signal(options.problemCode ?? 'problem.generic'),
          },
        },
        { provide: Clipboard, useValue: { copy: () => true } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(RecoveryKeyStepPage);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      fixture,
      navigate,
    };
  }

  function continueButton(loader: HarnessLoader): Promise<MatButtonHarness> {
    return loader.getHarness(MatButtonHarness.with({ text: 'Continue' }));
  }

  it('shows the new key once with the shared display and explains that it replaces the old one', async () => {
    const { element } = await render(recoveryKey);

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Save your new recovery key');
    expect(element.textContent).toContain("It's shown only once.");
    const groups = Array.from(
      element.querySelectorAll('app-recovery-key-display [role="group"] span'),
    );
    expect(groups.map((span) => span.textContent)).toEqual([
      'AAAA',
      'BBBB',
      'CCCC',
      'DDDD',
      'EEEE',
      'FFFF',
      'GGGG',
      'HHHH',
    ]);
  });

  it.each([
    [false, 'Step 2 of 2'],
    [true, 'Step 3 of 3'],
  ])('counts the last step when the recovery had TOTP is %s', async (withTotp, caption) => {
    const { element } = await render(recoveryKey, { withTotp });

    expect(element.querySelector('app-step-progress')?.textContent).toContain(caption);
  });

  it('keeps Continue disabled until the key is confirmed saved', async () => {
    const { loader, navigate } = await render(recoveryKey);

    const button = await continueButton(loader);
    expect(await button.isDisabled()).toBe(true);
    await (
      await loader.getHarness(MatCheckboxHarness.with({ label: 'I saved my recovery key' }))
    ).check();

    expect(await button.isDisabled()).toBe(false);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('acknowledges the key and moves to the done step', async () => {
    const acknowledge = vi.fn(() => Promise.resolve(true));
    const { loader, navigate } = await render(recoveryKey, { acknowledge });
    await (await loader.getHarness(MatCheckboxHarness)).check();

    await (await continueButton(loader)).click();

    expect(acknowledge).toHaveBeenCalledOnce();
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery', 'session', 'done']);
  });

  it('stays and shows the problem when the acknowledgment fails', async () => {
    const { loader, element, navigate } = await render(recoveryKey, {
      acknowledge: () => Promise.resolve(false),
      problemCode: 'authentication.required',
    });
    await (await loader.getHarness(MatCheckboxHarness)).check();

    await (await continueButton(loader)).click();

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Sign in to continue.',
    );
    expect(navigate).not.toHaveBeenCalled();
  });

  it('explains that a reloaded page cannot show the key again and still lets the person continue', async () => {
    const acknowledge = vi.fn(() => Promise.resolve(true));
    const { loader, element, navigate } = await render(null, { acknowledge });

    expect(element.querySelector('[role="group"]')).toBeNull();
    expect(element.querySelector('app-step-progress')).toBeNull();
    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      "Your new key can't be shown again",
    );
    expect(element.textContent).toContain('You can create a new one in Security.');
    const button = await continueButton(loader);
    expect(await button.isDisabled()).toBe(false);
    await button.click();

    expect(acknowledge).not.toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/recovery', 'session', 'done']);
  });

  it('clears the key from memory when the page is destroyed', async () => {
    const { fixture } = await render(recoveryKey);

    fixture.destroy();

    expect(clearRecoveryKey).toHaveBeenCalledOnce();
  });

  it('does not offer a language selector on this step', async () => {
    const { loader, element } = await render(recoveryKey);

    expect(await loader.getAllHarnesses(MatSelectHarness)).toHaveLength(0);
    expect(element.querySelector('app-language-selector')).toBeNull();
  });
});
