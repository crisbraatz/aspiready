import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { describe, expect, it, vi } from 'vitest';

import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { CreatedAccount, InvitationAcceptance } from '../invitation-acceptance';
import { AccountCreatedPage } from './account-created-page';

describe('AccountCreatedPage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();

  async function render(
    account: CreatedAccount | null,
  ): Promise<{ loader: HarnessLoader; element: HTMLElement }> {
    TestBed.configureTestingModule({
      providers: [
        { provide: InvitationAcceptance, useValue: { createdAccount: signal(account) } },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    const fixture = TestBed.createComponent(AccountCreatedPage);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
    };
  }

  it('confirms the account with the name and e-mail and offers no action', async () => {
    const { element } = await render({ name: 'Ana', email: 'ana@example.com' });

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Your account is ready');
    expect(element.textContent).toContain('Ana');
    expect(element.textContent).toContain('ana@example.com');
    expect(element.querySelector('app-step-progress')).toBeNull();
    expect(element.querySelector('button, a')).toBeNull();
  });

  it('shows only the confirmation when the account is not known after a reload', async () => {
    const { element } = await render(null);

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Your account is ready');
    expect(element.querySelector('dl')).toBeNull();
  });

  it('switches language from the footer selector', async () => {
    const { loader } = await render(null);

    const select = await loader.getHarness(MatSelectHarness);
    await select.clickOptions({ text: 'Português (Brasil)' });

    expect(switchLanguage).toHaveBeenCalledWith('pt-BR');
  });
});
