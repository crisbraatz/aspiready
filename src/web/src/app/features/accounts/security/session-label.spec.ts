import { describe, expect, it } from 'vitest';

import { describeSession } from './session-label';

describe('describeSession', () => {
  it.each([
    ['Chrome', 'macOS', 'Chrome on macOS'],
    ['Samsung Internet', 'Android', 'Samsung Internet on Android'],
    ['Firefox', 'Unknown', 'Firefox'],
    ['Unknown', 'Linux', 'Unknown browser on Linux'],
    ['Unknown', 'Unknown', 'Unknown device'],
    ['', '', 'Unknown device'],
  ])('describes %s on %s as "%s"', (browser, operatingSystem, expected) => {
    expect(describeSession({ browser, operatingSystem })).toBe(expected);
  });
});
