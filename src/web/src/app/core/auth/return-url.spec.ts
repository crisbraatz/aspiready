import { describe, expect, it } from 'vitest';

import { toReturnUrl } from './return-url';

describe('return URL', () => {
  it.each(['/account/security', '/account/security?tab=sessions', '/invitation/name#top', '/'])(
    'accepts the local path %s',
    (value) => {
      expect(toReturnUrl(value)).toBe(value);
    },
  );

  it.each([
    'https://evil.test/account',
    'http://evil.test',
    '//evil.test',
    '///evil.test',
    '/\\evil.test',
    '\\\\evil.test',
    '/account\\..\\evil',
    'javascript:alert(1)',
    'account/security',
    '/path\nwith-newline',
    '/path\twith-tab',
    '/path\u0000null',
    '',
  ])('rejects %j', (value) => {
    expect(toReturnUrl(value)).toBeNull();
  });

  it.each([null, undefined, 42, ['/account/security']])(
    'rejects the non-string value %j',
    (value) => {
      expect(toReturnUrl(value)).toBeNull();
    },
  );
});
