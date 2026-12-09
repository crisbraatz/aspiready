import { describe, expect, it } from 'vitest';

import { initialsOf } from './initials';

describe('initialsOf', () => {
  it.each([
    ['Acme Ltd', 'AL'],
    ['  initial   org  ', 'IO'],
    ['Acme', 'A'],
    ['one two three', 'OT'],
    ['élan vital', 'ÉV'],
    ['', '?'],
    [null, '?'],
  ])('shows %j as %s', (name, expected) => {
    expect(initialsOf(name)).toBe(expected);
  });
});
