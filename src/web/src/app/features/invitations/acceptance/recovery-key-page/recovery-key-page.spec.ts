import { Clipboard } from '@angular/cdk/clipboard';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatCheckboxHarness } from '@angular/material/checkbox/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, describe, expect, it, type MockInstance, vi } from 'vitest';

import { ProblemCode } from '../../../../core/http/problem-messages';
import { InvitationAcceptance } from '../invitation-acceptance';
import { RecoveryKeyPage } from './recovery-key-page';

const recoveryKey = 'AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH';
const organizationIdentifier = '0193a1f0-0000-7000-8000-000000000001';

describe('RecoveryKeyPage', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  async function render(
    key: string | null,
    acknowledge: () => Promise<boolean> = () => Promise.resolve(true),
    problemCode: ProblemCode = 'problem.generic',
    organizationId: string | null = organizationIdentifier,
    member = false,
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    copy: ReturnType<typeof vi.fn>;
    navigate: MockInstance<Router['navigate']>;
  }> {
    const copy = vi.fn(() => true);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: InvitationAcceptance,
          useValue: {
            recoveryKey: signal(key),
            acknowledgeRecoveryKey: acknowledge,
            problemCode: signal(problemCode),
            organizationId: signal(organizationId),
            memberInvitation: signal(member),
          },
        },
        { provide: Clipboard, useValue: { copy } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(RecoveryKeyPage);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      copy,
      navigate,
    };
  }

  function continueButton(loader: HarnessLoader): Promise<MatButtonHarness> {
    return loader.getHarness(MatButtonHarness.with({ text: 'Continue' }));
  }

  it('shows the key in eight groups of four with an accessible name', async () => {
    const { element } = await render(recoveryKey);

    const group = element.querySelector('[role="group"]');
    const groups = Array.from(group?.querySelectorAll('span') ?? []).map(
      (span) => span.textContent,
    );

    expect(groups).toEqual(['AAAA', 'BBBB', 'CCCC', 'DDDD', 'EEEE', 'FFFF', 'GGGG', 'HHHH']);
    expect(group?.getAttribute('aria-label')).toBe(`Your recovery key: ${groups.join(', ')}`);
    expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 3 of 3');
  });

  it('uses the monospace face for the key only', async () => {
    const { element } = await render(recoveryKey);

    expect(element.querySelector('[role="group"]')?.classList).toContain('font-mono');
    expect(element.querySelector('h1')?.classList).not.toContain('font-mono');
  });

  it('copies the whole key and announces Copied politely, then clears it', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const { loader, element, copy } = await render(recoveryKey);
    const live = element.querySelector('[aria-live="polite"]');

    const copyButton = await loader.getHarness(MatButtonHarness.with({ text: 'Copy' }));
    await copyButton.click();

    expect(copy).toHaveBeenCalledWith(recoveryKey);
    expect(live?.textContent.trim()).toBe('Copied');
    await vi.advanceTimersByTimeAsync(3000);
    expect(live?.textContent.trim()).toBe('');
  });

  it('keeps Continue disabled until the key is confirmed saved', async () => {
    const { loader, navigate } = await render(recoveryKey);

    const button = await continueButton(loader);
    expect(await button.isDisabled()).toBe(true);
    const checkbox = await loader.getHarness(
      MatCheckboxHarness.with({ label: 'I saved my recovery key' }),
    );
    await checkbox.check();

    expect(await button.isDisabled()).toBe(false);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('continues to the Members page after a member invitation', async () => {
    const acknowledge = vi.fn(() => Promise.resolve(true));
    const { loader, navigate } = await render(
      recoveryKey,
      acknowledge,
      'problem.generic',
      organizationIdentifier,
      true,
    );
    await (await loader.getHarness(MatCheckboxHarness)).check();

    await (await continueButton(loader)).click();

    expect(navigate).toHaveBeenCalledExactlyOnceWith([
      '/organizations',
      organizationIdentifier,
      'members',
    ]);
  });

  it('acknowledges the key and continues to the configuration of the organization', async () => {
    const acknowledge = vi.fn(() => Promise.resolve(true));
    const { loader, navigate } = await render(recoveryKey, acknowledge);
    const checkbox = await loader.getHarness(MatCheckboxHarness);
    await checkbox.check();

    await (await continueButton(loader)).click();

    expect(acknowledge).toHaveBeenCalledOnce();
    expect(navigate).toHaveBeenCalledExactlyOnceWith(
      ['/organizations', organizationIdentifier, 'configure'],
      { queryParams: { setup: 'new' } },
    );
  });

  it('stays and shows the problem when the acknowledgment fails', async () => {
    const { loader, element, navigate } = await render(
      recoveryKey,
      () => Promise.resolve(false),
      'authentication.required',
    );
    await (await loader.getHarness(MatCheckboxHarness)).check();

    await (await continueButton(loader)).click();

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Sign in to continue.',
    );
    expect(navigate).not.toHaveBeenCalled();
  });

  it('explains that a reloaded page cannot show the key again', async () => {
    const acknowledge = vi.fn(() => Promise.resolve(true));
    const { loader, element, navigate } = await render(null, acknowledge);

    expect(element.querySelector('[role="group"]')).toBeNull();
    expect(element.textContent).toContain("This key can't be shown again.");
    const button = await continueButton(loader);
    expect(await button.isDisabled()).toBe(false);
    await button.click();

    expect(acknowledge).not.toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledExactlyOnceWith(
      ['/organizations', organizationIdentifier, 'configure'],
      { queryParams: { setup: 'new' } },
    );
  });

  it('falls back to Security when the organization is unknown after a reload', async () => {
    const { loader, navigate } = await render(null, undefined, undefined, null);

    await (await continueButton(loader)).click();

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/account', 'security']);
  });

  it('does not offer a language selector on this step', async () => {
    const { loader, element } = await render(recoveryKey);

    expect(await loader.getAllHarnesses(MatSelectHarness)).toHaveLength(0);
    expect(element.querySelector('app-language-selector')).toBeNull();
  });
});
