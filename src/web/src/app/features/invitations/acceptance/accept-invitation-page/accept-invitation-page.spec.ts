import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, type MockInstance, vi } from 'vitest';

import { PRODUCT_NAME } from '../../../../core/brand/product-name';
import { ProblemCode } from '../../../../core/http/problem-messages';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { InvitationAcceptance } from '../invitation-acceptance';
import { AcceptInvitationPage } from './accept-invitation-page';

describe('AcceptInvitationPage', () => {
  const setName = vi.fn<(name: string) => void>();
  const switchLanguage = vi.fn<(code: string) => void>();
  const consumed = signal(false);

  async function render(
    options: {
      name?: string;
      problems?: ProblemCode[];
      mode?: string;
      organization?: string | null;
      member?: boolean;
    } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    fixture: ComponentFixture<AcceptInvitationPage>;
    navigate: MockInstance<Router['navigate']>;
  }> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: InvitationAcceptance,
          useValue: {
            summary: signal({ email: 'ana@example.com', expiresAt: '2026-12-02T10:00:00Z' }),
            organizationName: signal(options.organization ?? null),
            memberInvitation: signal(options.member ?? false),
            organizationRole: signal('administrator'),
            name: signal(options.name ?? ''),
            setName,
            takeNameProblems: () => {
              consumed.set(true);
              return options.problems ?? [];
            },
          },
        },
        { provide: LocalizationSettings, useValue: { mode: signal(options.mode ?? 'multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(AcceptInvitationPage);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      fixture,
      navigate,
    };
  }

  async function submitName(loader: HarnessLoader, name: string): Promise<void> {
    const input = await loader.getHarness(MatInputHarness);
    await input.setValue(name);
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Continue' }));
    await button.click();
  }

  async function errorsOf(loader: HarnessLoader): Promise<string[]> {
    const field = await loader.getHarness(MatFormFieldHarness);
    return field.getTextErrors();
  }

  it('names the organization and the role when the invitation is for a member', async () => {
    const { element } = await render({ organization: 'Acme', member: true });

    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      "You're invited to join Acme as Administrator",
    );
    expect(element.textContent).toContain(
      "Create your account to join it. You'll see its members next.",
    );
    expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 1 of 3');
  });

  it('names the organization when the invitation is for one', async () => {
    const { element } = await render({ organization: 'Acme' });

    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      "You're invited to administer Acme",
    );
  });

  it('shows step 1, the invitation e-mail as read-only text and the hint', async () => {
    const { element, loader } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      `You're invited to set up ${PRODUCT_NAME.display}`,
    );
    expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 1 of 3');
    expect(element.querySelector('dd')?.textContent.trim()).toBe('ana@example.com');
    expect(element.querySelector('input[readonly], input[disabled]')).toBeNull();
    const field = await loader.getHarness(MatFormFieldHarness);
    expect(await field.getTextHints()).toEqual(['1–100 characters']);
  });

  it('prefills the name that was kept for this session', async () => {
    const { loader } = await render({ name: 'Ana' });

    const input = await loader.getHarness(MatInputHarness);

    expect(await input.getValue()).toBe('Ana');
  });

  it('requires a name before moving on', async () => {
    const { loader, navigate } = await render();

    await submitName(loader, '');

    expect(await errorsOf(loader)).toEqual(['Enter your name.']);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('treats a name of only spaces as missing', async () => {
    const { loader, navigate } = await render();

    await submitName(loader, '    ');

    expect(await errorsOf(loader)).toEqual(['Enter your name.']);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('rejects a trimmed name longer than 100 characters', async () => {
    const { loader, navigate } = await render();

    await submitName(loader, 'a'.repeat(101));

    expect(await errorsOf(loader)).toEqual(['Use 100 characters or fewer.']);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('accepts 100 characters once the surrounding spaces are trimmed', async () => {
    const { loader, navigate } = await render();

    await submitName(loader, ` ${'a'.repeat(100)} `);

    expect(setName).toHaveBeenCalledWith('a'.repeat(100));
    expect(navigate).toHaveBeenCalledWith(['../passkey'], expect.anything());
  });

  it('shows the field error the server reported and clears it when the name changes', async () => {
    const { loader } = await render({ name: 'Ana', problems: ['account.name.tooLong'] });

    expect(await errorsOf(loader)).toEqual(['Use 100 characters or fewer.']);
    const input = await loader.getHarness(MatInputHarness);
    await input.setValue('Ana B');

    expect(await errorsOf(loader)).toEqual([]);
  });

  it('keeps the typed name before switching language', async () => {
    const { loader } = await render();
    const input = await loader.getHarness(MatInputHarness);
    await input.setValue('  Ana  ');

    const select = await loader.getHarness(MatSelectHarness);
    await select.clickOptions({ text: 'Español' });

    expect(setName).toHaveBeenCalledWith('Ana');
    expect(switchLanguage).toHaveBeenCalledWith('es');
  });

  it('hides the language selector in single mode', async () => {
    const { loader } = await render({ mode: 'single' });

    expect(await loader.getAllHarnesses(MatSelectHarness)).toHaveLength(0);
  });
});
