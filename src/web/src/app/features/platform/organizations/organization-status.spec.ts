import { describe, expect, it } from 'vitest';

import { platformStatusLabel, platformStatusOf, platformStatusTone } from './organization-status';

describe('organization status', () => {
  it.each([
    ['preparing', 'preparing', 'Preparing', 'neutral'],
    ['needsConfiguration', 'needsConfiguration', 'Needs configuration', 'primary'],
    ['active', 'active', 'Active', 'success'],
    ['suspended', 'suspended', 'Suspended', 'error'],
    ['anything else', 'preparing', 'Preparing', 'neutral'],
  ] as const)('reads %s as %s, labelled %s with the %s tone', (value, status, label, tone) => {
    expect(platformStatusOf(value)).toBe(status);
    expect(platformStatusLabel(status)).toBe(label);
    expect(platformStatusTone(status)).toBe(tone);
  });
});
