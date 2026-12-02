import { ComponentRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it, vi } from 'vitest';

import { InvitationLinkState } from '../invitation-acceptance';
import { InvitationState } from './invitation-state';

describe('InvitationState', () => {
  async function render(
    kind: InvitationLinkState,
    retryAfterSeconds: number | null = null,
  ): Promise<{ element: HTMLElement; component: ComponentRef<InvitationState> }> {
    const fixture = TestBed.createComponent(InvitationState);
    fixture.componentRef.setInput('kind', kind);
    fixture.componentRef.setInput('retryAfterSeconds', retryAfterSeconds);
    await fixture.whenStable();

    return { element: fixture.nativeElement as HTMLElement, component: fixture.componentRef };
  }

  it.each<[InvitationLinkState, string]>([
    ['loading', 'Checking your invitation…'],
    ['invalid', "This invitation link isn't valid"],
    ['expired', 'This invitation has expired'],
    ['rateLimited', 'Too many attempts'],
    ['unavailable', "We can't check invitations right now"],
    ['error', 'Something went wrong'],
  ])('shows the %s title as the page heading', async (kind, title) => {
    const { element } = await render(kind);

    expect(element.querySelector('h1')?.textContent.trim()).toBe(title);
  });

  it('shows an indeterminate progress bar and marks itself busy while loading', async () => {
    const { element } = await render('loading');

    expect(element.querySelector('mat-progress-bar')?.getAttribute('aria-labelledby')).toBe(
      element.querySelector('h1')?.id,
    );
    expect(element.getAttribute('aria-busy')).toBe('true');
  });

  it.each<[number | null, string]>([
    [null, 'Try again in 1 minute.'],
    [30, 'Try again in 1 minute.'],
    [61, 'Try again in 2 minutes.'],
    [900, 'Try again in 15 minutes.'],
  ])('rounds a retry delay of %s seconds up to whole minutes', async (seconds, text) => {
    const { element } = await render('rateLimited', seconds);

    expect(element.querySelector('p')?.textContent.trim()).toBe(text);
  });

  it('offers a retry only for the generic error state', async () => {
    const error = await render('error');
    const invalid = await render('invalid');

    expect(error.element.querySelector('button')?.textContent.trim()).toBe('Try again');
    expect(invalid.element.querySelector('button')).toBeNull();
  });

  it('emits retry when the button is pressed', async () => {
    const fixture = TestBed.createComponent(InvitationState);
    fixture.componentRef.setInput('kind', 'error');
    const retried = vi.fn();
    fixture.componentInstance.retry.subscribe(retried);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector('button')?.click();

    expect(retried).toHaveBeenCalledOnce();
  });
});
