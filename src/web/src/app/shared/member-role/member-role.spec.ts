import { describe, expect, it } from 'vitest';

import { isAdministrator, roleLabel } from './member-role';

describe('member role', () => {
  it('recognizes administrators', () => {
    expect(isAdministrator('administrator')).toBe(true);
    expect(isAdministrator('member')).toBe(false);
  });

  it('labels the two roles', () => {
    expect(roleLabel('administrator')).toBe('Administrator');
    expect(roleLabel('member')).toBe('Member');
  });
});
