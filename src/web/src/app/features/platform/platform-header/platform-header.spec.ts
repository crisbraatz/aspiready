import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { describe, expect, it } from 'vitest';

import { PlatformHeader, PlatformSection } from './platform-header';

@Component({
  imports: [PlatformHeader],
  template: `
    <app-platform-header [section]="section()">
      <a platformBack href="/platform/accounts">Back to accounts</a>
      <h1>Account</h1>
    </app-platform-header>
  `,
})
class Host {
  readonly section = signal<PlatformSection>('organizations');
}

describe('PlatformHeader', () => {
  function render(section: PlatformSection): HTMLElement {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.section.set(section);
    fixture.detectChanges();

    return fixture.nativeElement as HTMLElement;
  }

  it('shows the badge and a link back to Security', () => {
    const element = render('organizations');
    const back = Array.from(element.querySelectorAll('a')).find(
      (anchor) => anchor.textContent.trim() === 'Back to Security',
    );

    expect(element.textContent).toContain('Platform admin');
    expect(back?.getAttribute('href')).toBe('/account/security');
  });

  it('links Organizations and Accounts in a navigation', () => {
    const links = Array.from(render('organizations').querySelectorAll('nav a')).map((anchor) => [
      anchor.textContent.trim(),
      anchor.getAttribute('href'),
    ]);

    expect(links).toEqual([
      ['Organizations', '/platform/organizations'],
      ['Accounts', '/platform/accounts'],
    ]);
  });

  it.each([
    ['organizations', 'Organizations'],
    ['accounts', 'Accounts'],
  ] as const)('marks only the %s link as the current page', (section, label) => {
    const links = Array.from(render(section).querySelectorAll('nav a'));
    const current = links.filter((anchor) => anchor.getAttribute('aria-current') === 'page');

    expect(current.map((anchor) => anchor.textContent.trim())).toEqual([label]);
  });

  it('projects the back link above the title and draws the Plum line', () => {
    const element = render('accounts');

    const back = element.querySelector('a[platformBack]');
    const title = element.querySelector('h1');

    expect(back?.textContent).toBe('Back to accounts');
    expect(back?.compareDocumentPosition(title as Node)).toBe(Node.DOCUMENT_POSITION_FOLLOWING);
    expect(title?.textContent).toBe('Account');
    expect(element.querySelector('.bg-secondary[aria-hidden="true"]')).not.toBeNull();
  });
});
