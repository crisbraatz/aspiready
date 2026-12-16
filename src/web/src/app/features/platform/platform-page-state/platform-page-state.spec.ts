import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';

import { PlatformPageState, PlatformPageStateKind, PlatformSubject } from './platform-page-state';

describe('PlatformPageState', () => {
  function render(state: PlatformPageStateKind, subject: PlatformSubject) {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(PlatformPageState);
    fixture.componentRef.setInput('state', state);
    fixture.componentRef.setInput('subject', subject);
    fixture.detectChanges();

    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('names what is loading', () => {
    const { element } = render('loading', 'accounts');

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Loading accounts…');
    expect(element.querySelector('mat-progress-bar')).not.toBeNull();
  });

  it.each([
    ['accounts', 'manage the accounts'],
    ['account', 'manage the accounts'],
    ['organizations', 'manage the organizations'],
    ['organization', 'manage the organizations'],
  ] as const)(
    'explains the forbidden state of %s with a way back to your organizations',
    (subject, text) => {
      const { element } = render('forbidden', subject);

      expect(element.querySelector('h1')?.textContent.trim()).toBe("You can't open this page");
      expect(element.querySelector('p')?.textContent).toContain(text);
      expect(element.querySelector('a')?.getAttribute('href')).toBe('/organizations');
    },
  );

  it.each([
    ['account', "We can't find this account", '/platform/accounts', 'Back to accounts'],
    [
      'organization',
      "We can't find this organization",
      '/platform/organizations',
      'Back to organizations',
    ],
  ] as const)('says when the %s is gone', (subject, title, href, back) => {
    const { element } = render('notFound', subject);

    expect(element.querySelector('h1')?.textContent.trim()).toBe(title);
    expect(element.querySelector('a')?.getAttribute('href')).toBe(href);
    expect(element.querySelector('a')?.textContent.trim()).toBe(back);
  });

  it('asks to retry after an error', () => {
    const { fixture, element } = render('error', 'organization');
    const retry = vi.fn();
    fixture.componentInstance.retry.subscribe(retry);

    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't load this organization");
    element.querySelector('button')?.click();

    expect(retry).toHaveBeenCalledTimes(1);
  });
});
