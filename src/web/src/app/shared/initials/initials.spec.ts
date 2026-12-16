import { describe, expect, it } from 'vitest';

import { initialsOf } from './initials';

describe('initialsOf', () => {
  it.each([
    ['Acme Ltd', 'AL'],
    ['  initial   org  ', 'IO'],
    ['Acme', 'A'],
    ['one two three', 'OT'],
    ['élan vital', 'ÉV'],
    ['Organization 10', 'O10'],
    ['Organization 2', 'O2'],
    ['Organization 2024', 'O2'],
    ['', '?'],
    [null, '?'],
  ])('shows %j as %s', (name, expected) => {
    expect(initialsOf(name)).toBe(expected);
  });
});
