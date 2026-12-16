import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { describe, expect, it } from 'vitest';

import { AccountAreaPage } from './account-area-page';

@Component({ selector: 'app-profile-stub', template: '<p>Profile content</p>' })
class ProfileStub {}

@Component({ selector: 'app-preferences-stub', template: '<p>Preferences content</p>' })
class PreferencesStub {}

@Component({ selector: 'app-security-stub', template: '<p>Security content</p>' })
class SecurityStub {}

describe('AccountAreaPage', () => {
  async function open(
    url: string,
  ): Promise<{ element: HTMLElement; harness: RouterTestingHarness }> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          {
            path: 'account',
            component: AccountAreaPage,
            children: [
              { path: 'profile', component: ProfileStub },
              { path: 'preferences', component: PreferencesStub },
              { path: 'security', component: SecurityStub },
            ],
          },
        ]),
      ],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    await harness.fixture.whenStable();

    const element = harness.routeNativeElement;

    if (element === null) {
      throw new Error('The account area did not render.');
    }

    return { element, harness };
  }

  function tabs(element: HTMLElement): HTMLElement[] {
    return Array.from(element.querySelectorAll<HTMLElement>('[role="tab"]'));
  }

  it('shows the Account title and the three tabs in order', async () => {
    const { element } = await open('/account/profile');

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Account');
    expect(tabs(element).map((tab) => tab.textContent.trim())).toEqual([
      'Profile',
      'Preferences',
      'Security',
    ]);
    expect(element.querySelector('nav')?.getAttribute('aria-label')).toBe('Account sections');
  });

  it('leaves the landmark and the brand to the shell', async () => {
    const { element } = await open('/account/profile');

    expect(element.querySelector('main')).toBeNull();
    expect(element.querySelector('app-brand-logo')).toBeNull();
    expect(element.querySelectorAll('h1')).toHaveLength(1);
    expect(element.querySelector('app-language-selector')).toBeNull();
  });

  it.each([
    ['/account/profile', 'Profile', 'Profile content'],
    ['/account/preferences', 'Preferences', 'Preferences content'],
    ['/account/security', 'Security', 'Security content'],
  ])(
    'marks the tab of %s as the only selected one and shows its page',
    async (url, label, content) => {
      const { element } = await open(url);

      const selected = tabs(element).filter((tab) => tab.getAttribute('aria-selected') === 'true');

      expect(selected.map((tab) => tab.textContent.trim())).toEqual([label]);
      expect(element.querySelector('[role="tabpanel"]')?.textContent).toContain(content);
    },
  );

  it('follows the route when another tab is opened', async () => {
    const { element, harness } = await open('/account/profile');

    await harness.navigateByUrl('/account/security');
    await harness.fixture.whenStable();

    const selected = tabs(element).filter((tab) => tab.getAttribute('aria-selected') === 'true');
    expect(selected.map((tab) => tab.textContent.trim())).toEqual(['Security']);
  });

  it('opens a tab and keeps the focus on it', async () => {
    const { element, harness } = await open('/account/profile');
    const preferences = tabs(element)[1];

    preferences.focus();
    preferences.click();
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/account/preferences');
    expect(document.activeElement).toBe(preferences);
  });

  it('links the tabs to the panel they control', async () => {
    const { element } = await open('/account/profile');
    const panel = element.querySelector('[role="tabpanel"]');
    const active = tabs(element)[0];

    expect(panel?.getAttribute('aria-labelledby')).toBe(active.id);
    expect(active.getAttribute('aria-controls')).toBe(panel?.id);
  });
});
