import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { GeneralRateLimit } from './general-rate-limit';

describe('GeneralRateLimit', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2030-01-01T00:00:00Z'));
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  function create(): GeneralRateLimit {
    return TestBed.inject(GeneralRateLimit);
  }

  it('starts without a wait', () => {
    expect(create().wait()).toBeNull();
  });

  it('reports the wait the server asked for', () => {
    const limit = create();

    limit.report(42);

    expect(limit.wait()).toEqual({ deadline: Date.now() + 42_000, seconds: 42 });
  });

  it('waits a minute when the server did not say how long', () => {
    const limit = create();

    limit.report(null);

    expect(limit.wait()?.seconds).toBe(60);
  });

  it('rounds up and waits at least one second', () => {
    const limit = create();

    limit.report(0);
    expect(limit.wait()?.seconds).toBe(1);

    limit.clear();
    limit.report(1.2);
    expect(limit.wait()?.seconds).toBe(2);
  });

  it('keeps the larger remaining wait', () => {
    const limit = create();
    limit.report(120);

    vi.advanceTimersByTime(30_000);
    limit.report(10);

    expect(limit.wait()?.seconds).toBe(120);

    limit.report(300);

    expect(limit.wait()?.seconds).toBe(300);
  });

  it('replaces a wait that already ended', () => {
    const limit = create();
    limit.report(10);

    vi.advanceTimersByTime(20_000);
    limit.report(5);

    expect(limit.wait()?.seconds).toBe(5);
  });

  it('clears the wait', () => {
    const limit = create();
    limit.report(10);

    limit.clear();

    expect(limit.wait()).toBeNull();
  });

  it('is claimed while any local notice is shown', () => {
    const limit = create();

    expect(limit.claimed()).toBe(false);

    limit.claim();
    limit.claim();
    limit.release();

    expect(limit.claimed()).toBe(true);

    limit.release();

    expect(limit.claimed()).toBe(false);
  });

  it('never releases more than it was claimed', () => {
    const limit = create();

    limit.release();
    limit.claim();

    expect(limit.claimed()).toBe(true);
  });
});
