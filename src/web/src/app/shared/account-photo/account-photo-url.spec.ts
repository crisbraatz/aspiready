import { describe, expect, it } from 'vitest';

import { accountPhotoUrl } from './account-photo-url';

describe('accountPhotoUrl', () => {
  it('addresses the photo of the account by its version', () => {
    expect(accountPhotoUrl('0193', 'abc')).toBe('/api/accounts/0193/photo?v=abc');
  });

  it('encodes the version', () => {
    expect(accountPhotoUrl('0193', 'a b&c')).toBe('/api/accounts/0193/photo?v=a%20b%26c');
  });

  it.each([null, undefined])('has no address without a version (%s)', (version) => {
    expect(accountPhotoUrl('0193', version)).toBeNull();
  });
});
