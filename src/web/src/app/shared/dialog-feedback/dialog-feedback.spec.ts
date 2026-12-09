import { ComponentFixture, TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { DialogFeedback } from './dialog-feedback';

describe('DialogFeedback', () => {
  async function render(
    inputs: Record<string, unknown>,
  ): Promise<{ fixture: ComponentFixture<DialogFeedback>; element: HTMLElement }> {
    const fixture = TestBed.createComponent(DialogFeedback);
    fixture.componentRef.setInput('busyText', 'Saving…');

    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }

    await fixture.whenStable();

    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('says nothing while idle', async () => {
    const { element } = await render({});

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('');
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('announces the busy text politely', async () => {
    const { element } = await render({ busy: true });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Saving…');
  });

  it('shows a failure as an alert', async () => {
    const { element } = await render({ failure: 'Something went wrong. Try again.' });

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Something went wrong. Try again.',
    );
  });

  it('shows the rate limit instead of a failure', async () => {
    const { element } = await render({ rateLimitSeconds: 30, failure: 'ignored' });

    expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    expect(element.textContent).not.toContain('ignored');
  });
});
