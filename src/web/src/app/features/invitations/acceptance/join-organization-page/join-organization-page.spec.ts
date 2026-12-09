import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, type MockInstance, vi } from 'vitest';

import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { InvitationAcceptance, JoinOutcome, SessionAccount } from '../invitation-acceptance';
import { JoinOrganizationPage } from './join-organization-page';

describe('JoinOrganizationPage', () => {
  const organizationId = '0193a1f0-0000-7000-8000-000000000001';

  async function render(
    account: SessionAccount,
    outcome: JoinOutcome = { kind: 'joined', organizationId },
    member = false,
  ): Promise<{
    element: HTMLElement;
    fixture: ComponentFixture<JoinOrganizationPage>;
    navigate: MockInstance<Router['navigate']>;
    acceptance: { join: ReturnType<typeof vi.fn>; signOut: ReturnType<typeof vi.fn> };
  }> {
    const acceptance = {
      summary: signal({ email: 'Ana@Example.com', expiresAt: '2026-12-02T10:00:00Z' }),
      organizationName: signal('Acme'),
      memberInvitation: signal(member),
      organizationRole: signal('member'),
      currentAccount: vi.fn(() => Promise.resolve(account)),
      join: vi.fn(() => Promise.resolve(outcome)),
      signOut: vi.fn(() => Promise.resolve(true)),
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
    const fixture = TestBed.createComponent(JoinOrganizationPage);
    await fixture.whenStable();

    return { element: fixture.nativeElement as HTMLElement, fixture, navigate, acceptance };
  }

  function button(element: HTMLElement, text: string): HTMLButtonElement {
    const found = Array.from(element.querySelectorAll('button')).find((candidate) =>
      candidate.textContent.includes(text),
    );

    if (found === undefined) {
      throw new Error(`No button "${text}"`);
    }

    return found;
  }

  it('asks a signed out visitor to sign in and come back to the invitation', async () => {
    const { element } = await render({ kind: 'signedOut' });

    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      "You're invited to administer Acme",
    );
    const link = element.querySelector('a');
    expect(link?.textContent.trim()).toBe('Sign in');
    expect(link?.getAttribute('href')).toBe('/sign-in?returnUrl=%2Finvitation');
  });

  it('lets the invited account join and goes on to the configuration', async () => {
    const { element, fixture, navigate } = await render({
      kind: 'signedIn',
      email: 'ana@example.com',
    });

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Join Acme');
    button(element, 'Join organization').click();
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/organizations', organizationId, 'configure']);
  });

  it('lets a member invitation join and opens the Members page', async () => {
    const { element, fixture, navigate } = await render(
      { kind: 'signedIn', email: 'ana@example.com' },
      { kind: 'joined', organizationId },
      true,
    );

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Join Acme');
    expect(element.querySelector('p')?.textContent.trim()).toBe(
      "You'll join this organization as Member.",
    );
    button(element, 'Join organization').click();
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/organizations', organizationId, 'members']);
  });

  it('names the role for a signed out visitor with a member invitation', async () => {
    const { element } = await render({ kind: 'signedOut' }, undefined, true);

    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      "You're invited to join Acme as Member",
    );
  });

  it('says in the visitor language that the account already belongs to the organization', async () => {
    const { element, fixture } = await render(
      { kind: 'signedIn', email: 'ana@example.com' },
      { kind: 'failed', problemCode: 'membership.alreadyMember' },
      true,
    );

    button(element, 'Join organization').click();
    await fixture.whenStable();

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'This person is already a member of the organization.',
    );
  });

  it('shows the wrong account state without revealing the invited e-mail', async () => {
    const { element, acceptance, fixture } = await render({
      kind: 'signedIn',
      email: 'other@example.com',
    });

    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      'This invitation is for a different account',
    );
    expect(element.textContent.toLowerCase()).not.toContain('ana@example.com');

    button(element, 'Sign out').click();
    await fixture.whenStable();

    expect(acceptance.signOut).toHaveBeenCalled();
    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      "You're invited to administer Acme",
    );
  });

  it('switches to the wrong account state when the server refuses the join', async () => {
    const { element, fixture } = await render(
      { kind: 'signedIn', email: 'ana@example.com' },
      { kind: 'wrongAccount' },
    );

    button(element, 'Join organization').click();
    await fixture.whenStable();

    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      'This invitation is for a different account',
    );
  });

  it('returns to the entry page when the link stopped being valid', async () => {
    const { element, fixture, navigate } = await render(
      { kind: 'signedIn', email: 'ana@example.com' },
      { kind: 'link' },
    );

    button(element, 'Join organization').click();
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/invitation']);
  });

  it('shows a failure and lets the visitor try again', async () => {
    const { element, fixture } = await render(
      { kind: 'signedIn', email: 'ana@example.com' },
      { kind: 'failed', problemCode: 'problem.generic' },
    );

    button(element, 'Join organization').click();
    await fixture.whenStable();

    expect(element.querySelector('[role="alert"]')).not.toBeNull();
    expect(button(element, 'Join organization').disabled).toBe(false);
  });

  it('offers a retry when the account cannot be checked', async () => {
    const { element, acceptance, fixture } = await render({ kind: 'error' });

    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't check your account");
    acceptance.join.mockClear();
    button(element, 'Try again').click();
    await fixture.whenStable();

    expect(element.querySelector('h1')).not.toBeNull();
  });
});
