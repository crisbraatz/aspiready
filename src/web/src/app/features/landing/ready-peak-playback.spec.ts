import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { ReadyPeakPlayback } from './ready-peak-playback';

describe('ReadyPeakPlayback', () => {
  it('plays once per page load', () => {
    const playback = TestBed.inject(ReadyPeakPlayback);

    expect(playback.claim()).toBe(true);
    expect(playback.claim()).toBe(false);
    expect(playback.claim()).toBe(false);
  });
});
