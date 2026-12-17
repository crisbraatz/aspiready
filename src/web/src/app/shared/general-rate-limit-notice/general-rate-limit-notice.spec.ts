import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { GeneralRateLimit } from '../../core/http/general-rate-limit';
import { RateLimitNotice } from '../rate-limit-notice/rate-limit-notice';
import { GeneralRateLimitNotice } from './general-rate-limit-notice';

@Component({
  imports: [GeneralRateLimitNotice],
  template: '<app-general-rate-limit-notice />',
})
class Host {}

@Component({
  imports: [GeneralRateLimitNotice, RateLimitNotice],
  template: '<app-general-rate-limit-notice /><app-rate-limit-notice [seconds]="30" />',
})
class HostWithLocalNotice {}

describe('GeneralRateLimitNotice', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2030-01-01T00:00:00Z'));
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  async function render(host: typeof Host | typeof HostWithLocalNotice = Host) {
    await TestBed.configureTestingModule({ imports: [host] }).compileComponents();
    const fixture = TestBed.createComponent(host);
    await vi.advanceTimersByTimeAsync(20);

    return {
      element: (fixture.nativeElement as HTMLElement).querySelector(
        'app-general-rate-limit-notice',
      ),
      limit: TestBed.inject(GeneralRateLimit),
      advance: async (milliseconds: number) => {
        await vi.advanceTimersByTimeAsync(milliseconds);
        await vi.advanceTimersByTimeAsync(20);
      },
    };
  }

  it('stays empty without a wait', async () => {
    const { element } = await render();

    expect(element?.textContent.trim()).toBe('');
  });

  it('is a polite live region before and while it shows', async () => {
    const { element, limit, advance } = await render();

    expect(element?.getAttribute('aria-live')).toBe('polite');

    limit.report(30);
    await advance(0);

    expect(element?.getAttribute('aria-live')).toBe('polite');
  });

  it('shows the countdown and speaks the minutes once a wait is reported', async () => {
    const { element, limit, advance } = await render();

    limit.report(125);
    await advance(0);

    expect(element?.textContent).toContain('Too many requests at once. You can continue in');
    expect(element?.querySelector('time')?.textContent).toBe('2:05');
    expect(element?.querySelector('time')?.getAttribute('aria-hidden')).toBe('true');
    expect(element?.querySelector('.sr-only')?.textContent).toBe('3 minutes');
  });

  it('says one minute in the singular', async () => {
    const { element, limit, advance } = await render();

    limit.report(42);
    await advance(0);

    expect(element?.querySelector('.sr-only')?.textContent).toBe('1 minute');
  });

  it('counts down every second without changing what is spoken', async () => {
    const { element, limit, advance } = await render();
    limit.report(125);
    await advance(0);

    await advance(3000);

    expect(element?.querySelector('time')?.textContent).toBe('2:02');
    expect(element?.querySelector('.sr-only')?.textContent).toBe('3 minutes');
  });

  it('disappears at zero', async () => {
    const { element, limit, advance } = await render();
    limit.report(2);
    await advance(0);

    await advance(2000);

    expect(element?.querySelector('time')).toBeNull();
  });

  it('follows a larger wait that arrives later', async () => {
    const { element, limit, advance } = await render();
    limit.report(10);
    await advance(4000);

    limit.report(90);
    await advance(0);

    expect(element?.querySelector('time')?.textContent).toBe('1:30');
  });

  it('goes away when the wait is cleared', async () => {
    const { element, limit, advance } = await render();
    limit.report(30);
    await advance(0);

    limit.clear();
    await advance(0);

    expect(element?.querySelector('time')).toBeNull();
  });

  it('shows again for a new wait after it ended', async () => {
    const { element, limit, advance } = await render();
    limit.report(1);
    await advance(2000);

    limit.report(30);
    await advance(0);

    expect(element?.querySelector('time')?.textContent).toBe('0:30');
  });

  it('stays hidden while a local notice is shown', async () => {
    const { element, limit, advance } = await render(HostWithLocalNotice);

    limit.report(30);
    await advance(0);

    expect(element?.querySelector('time')).toBeNull();
  });
});
