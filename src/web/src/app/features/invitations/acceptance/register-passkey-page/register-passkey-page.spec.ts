import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, type MockInstance, vi } from 'vitest';

import { ProblemCode } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { InvitationAcceptance, PasskeyOutcome } from '../invitation-acceptance';
import { RegisterPasskeyPage } from './register-passkey-page';

describe('RegisterPasskeyPage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();
  const preparePasskey = vi.fn<() => Promise<void>>();

  async function render(
    createPasskey: () => Promise<PasskeyOutcome>,
    problemCode: ProblemCode = 'problem.generic',
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    navigate: MockInstance<Router['navigate']>;
  }> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: InvitationAcceptance,
          useValue: { createPasskey, preparePasskey, problemCode: signal(problemCode) },
        },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(RegisterPasskeyPage);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      navigate,
    };
  }

  async function create(loader: HarnessLoader): Promise<void> {
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Create passkey' }));
    await button.click();
  }

  it('explains the passkey on step 2', async () => {
    const { element } = await render(() => Promise.resolve('created'));

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Create your passkey');
    expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 2 of 3');
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('prepares the passkey options when the step opens', async () => {
    await render(() => Promise.resolve('created'));

    expect(preparePasskey).toHaveBeenCalledOnce();
  });

  it('shows the waiting state with a busy button and a disabled Back while the device asks', async () => {
    const { loader, element } = await render(() => new Promise<PasskeyOutcome>(() => undefined));

    await create(loader);

    const waiting = await loader.getHarness(
      MatButtonHarness.with({ text: 'Waiting for your device…' }),
    );
    const back = await loader.getHarness(MatButtonHarness.with({ text: 'Back' }));
    expect(await waiting.isDisabled()).toBe(true);
    expect(element.querySelector('[aria-busy="true"]')).not.toBeNull();
    expect(await back.isDisabled()).toBe(true);
  });

  it('continues to the recovery key when the account was created', async () => {
    const { loader, navigate } = await render(() => Promise.resolve('created'));

    await create(loader);

    expect(navigate).toHaveBeenCalledWith(['../recovery-key'], expect.anything());
  });

  it.each<[PasskeyOutcome, string]>([
    ['cancelled', 'Passkey creation was cancelled. Nothing was saved. Try again when ready.'],
    ['failed', "We couldn't create the passkey. Nothing was saved. Try again."],
    ['unsupported', "This browser can't create passkeys. Use a current browser or device."],
  ])('announces %s and lets the user try again', async (outcome, message) => {
    const { loader, element } = await render(() => Promise.resolve(outcome));

    await create(loader);

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(message);
    const retry = await loader.getHarness(MatButtonHarness.with({ text: 'Create passkey' }));
    expect(await retry.isDisabled()).toBe(false);
  });

  it('shows the message of an unexpected problem', async () => {
    const { loader, element } = await render(() => Promise.resolve('error'), 'antiforgery.invalid');

    await create(loader);

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Your session check failed. Reload the page and try again.',
    );
  });

  it('goes back to the name step when the server rejected the name', async () => {
    const { loader, navigate } = await render(() => Promise.resolve('name'));

    await create(loader);

    expect(navigate).toHaveBeenCalledWith(['../name'], expect.anything());
  });

  it('returns to the entry page when the invitation stopped being valid', async () => {
    const { loader, navigate } = await render(() => Promise.resolve('link'));

    await create(loader);

    expect(navigate).toHaveBeenCalledWith(['/invitation']);
  });

  it('goes back to the name step with the Back button', async () => {
    const { loader, navigate } = await render(() => Promise.resolve('created'));

    const back = await loader.getHarness(MatButtonHarness.with({ text: 'Back' }));
    await back.click();

    expect(navigate).toHaveBeenCalledWith(['../name'], expect.anything());
  });

  it('switches language from the footer selector', async () => {
    const { loader } = await render(() => Promise.resolve('created'));

    const select = await loader.getHarness(MatSelectHarness);
    await select.clickOptions({ text: 'Español' });

    expect(switchLanguage).toHaveBeenCalledWith('es');
  });
});
