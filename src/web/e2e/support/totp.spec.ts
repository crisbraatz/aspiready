import { expect, test } from '@playwright/test';

import { decodeBase32, encodeBase32, totpCode, wrongTotpCode } from './totp';

const rfcSeed = '12345678901234567890';
const rfcSecret = encodeBase32(Buffer.from(rfcSeed, 'ascii'));

const rfcVectors = [
  { seconds: 59, code: '287082' },
  { seconds: 1_111_111_109, code: '081804' },
  { seconds: 1_111_111_111, code: '050471' },
  { seconds: 1_234_567_890, code: '005924' },
  { seconds: 2_000_000_000, code: '279037' },
  { seconds: 20_000_000_000, code: '353130' },
] as const;

test.describe('totp helper', () => {
  test.skip(
    ({ isMobile, colorScheme, locale }) => isMobile || colorScheme !== 'light' || locale !== 'en',
    'The helper is checked once.',
  );

  for (const { seconds, code } of rfcVectors) {
    test(`matches the RFC 6238 SHA-1 vector at ${String(seconds)} s`, () => {
      expect(totpCode(rfcSecret, new Date(seconds * 1000))).toBe(code);
    });
  }

  test('encodes and decodes Base32 both ways', () => {
    expect(decodeBase32(rfcSecret).toString('ascii')).toBe(rfcSeed);
    expect(encodeBase32(Buffer.from('foobar', 'ascii'))).toBe('MZXW6YTBOI');
  });

  test('never returns an accepted code as the wrong one', () => {
    const now = new Date(1_234_567_890_000);

    expect(wrongTotpCode(rfcSecret, now)).not.toBe(totpCode(rfcSecret, now));
  });
});
