import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { GeneralRateLimit } from '../../core/http/general-rate-limit';
import { RateLimitNotice } from './rate-limit-notice';

@Component({
  imports: [RateLimitNotice],
  template: `<app-rate-limit-notice [seconds]="seconds()" (elapsed)="elapsed()" />`,
})
class Host {
  readonly seconds = signal<number | null>(299);
  readonly elapsed = vi.fn();
}

describe('RateLimitNotice', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  async function render(seconds: number | null): Promise<{
    element: HTMLElement;
    fixture: ComponentFixture<Host>;
    host: Host;
    advance: (milliseconds: number) => Promise<void>;
  }> {
    await TestBed.configureTestingModule({ imports: [Host] }).compileComponents();
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.seconds.set(seconds);
    await vi.advanceTimersByTimeAsync(20);

    return {
      element: fixture.nativeElement as HTMLElement,
      fixture,
      host: fixture.componentInstance,
      advance: async (milliseconds) => {
        await vi.advanceTimersByTimeAsync(milliseconds);
        await vi.advanceTimersByTimeAsync(20);
      },
    };
  }

  it('announces the wait as an alert and shows the countdown', async () => {
    const { element } = await render(299);

    const notice = element.querySelector('app-rate-limit-notice');

    expect(notice?.getAttribute('role')).toBe('alert');
    expect(notice?.querySelector('time')?.textContent).toBe('4:59');
    expect(notice?.querySelector('.sr-only')?.textContent).toBe('5 minutes');
  });

  it('counts down every second without changing what is spoken', async () => {
    const { element, advance } = await render(299);

    await advance(3000);

    expect(element.querySelector('time')?.textContent).toBe('4:56');
    expect(element.querySelector('.sr-only')?.textContent).toBe('5 minutes');
  });

  it('says one minute in the singular', async () => {
    const { element } = await render(45);

    expect(element.querySelector('.sr-only')?.textContent).toBe('1 minute');
  });

  it('tells the page when the wait is over, once', async () => {
    const { host, element, advance } = await render(2);

    await advance(1000);
    expect(host.elapsed).not.toHaveBeenCalled();

    await advance(5000);

    expect(element.querySelector('time')?.textContent).toBe('0:00');
    expect(host.elapsed).toHaveBeenCalledOnce();
  });

  it('waits a minute when the server did not say how long', async () => {
    const { element } = await render(null);

    expect(element.querySelector('time')?.textContent).toBe('1:00');
  });

  it('starts again when a new wait arrives', async () => {
    const { host, element, advance } = await render(10);
    await advance(4000);

    host.seconds.set(120);
    await advance(0);

    expect(element.querySelector('time')?.textContent).toBe('2:00');
  });

  it('claims the general limit while it is shown and releases it when it goes', async () => {
    const { fixture } = await render(30);
    const limit = TestBed.inject(GeneralRateLimit);

    expect(limit.claimed()).toBe(true);

    fixture.destroy();

    expect(limit.claimed()).toBe(false);
  });
});
