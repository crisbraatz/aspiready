import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, type MockInstance, vi } from 'vitest';

import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { InvitationAcceptance, InvitationLinkState } from '../invitation-acceptance';
import { InvitationEntryPage } from './invitation-entry-page';

describe('InvitationEntryPage', () => {
  async function render(
    opens: boolean,
    state: InvitationLinkState,
    existingAccount = false,
  ): Promise<{ element: HTMLElement; navigate: MockInstance<Router['navigate']> }> {
    const acceptance = {
      state: signal(state),
      existingAccount: signal(existingAccount),
      retryAfterSeconds: signal<number | null>(null),
      open: vi.fn(() => Promise.resolve(opens)),
    };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: InvitationAcceptance, useValue: acceptance },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage: vi.fn() } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(InvitationEntryPage);
    await fixture.whenStable();

    return { element: fixture.nativeElement as HTMLElement, navigate };
  }

  it('opens the invitation and moves on to the name step when it is valid', async () => {
    const { navigate } = await render(true, 'ready');

    expect(navigate).toHaveBeenCalledWith(['name'], expect.objectContaining({ replaceUrl: true }));
  });

  it('sends an invitation for an existing account to the join step', async () => {
    const { navigate } = await render(true, 'ready', true);

    expect(navigate).toHaveBeenCalledWith(['join'], expect.objectContaining({ replaceUrl: true }));
  });

  it('shows the state of the link and stays when the invitation is not valid', async () => {
    const { element, navigate } = await render(false, 'invalid');

    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      "This invitation link isn't valid",
    );
    expect(navigate).not.toHaveBeenCalled();
  });

  it('keeps the loading state visible while the invitation is ready and navigating', async () => {
    const { element } = await render(true, 'ready');

    expect(element.querySelector('mat-progress-bar')).not.toBeNull();
  });

  it('offers the language selector in the footer', async () => {
    const { element } = await render(false, 'invalid');

    expect(element.querySelector('app-language-selector mat-select')).not.toBeNull();
  });
});
