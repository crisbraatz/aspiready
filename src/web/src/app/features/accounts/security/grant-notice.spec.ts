import { describe, expect, it } from 'vitest';

import { grantNoticeMessage, noticeOfPasskeyFailure } from './grant-notice';

describe('grant notice', () => {
  it('has no message without a notice', () => {
    expect(grantNoticeMessage(null)).toBeNull();
  });

  it.each([
    ['cancelled', 'Passkey confirmation was cancelled. Nothing was changed. Try again when ready.'],
    ['unsupported', "This browser can't use passkeys. Use a current browser or device."],
    ['expired', 'Your confirmation has expired. Start again.'],
  ] as const)('words the %s notice', (notice, message) => {
    expect(grantNoticeMessage(notice)).toBe(message);
  });

  it('words a problem notice', () => {
    expect(grantNoticeMessage({ problem: 'rateLimit.exceeded' })).toBe(
      'Too many attempts. Try again later.',
    );
  });

  it('turns passkey failures into notices', () => {
    expect(noticeOfPasskeyFailure('cancelled', 'problem.generic')).toBe('cancelled');
    expect(noticeOfPasskeyFailure('unsupported', 'problem.generic')).toBe('unsupported');
    expect(noticeOfPasskeyFailure('failed', 'problem.generic')).toEqual({
      problem: 'grant.ceremonyFailed',
    });
    expect(noticeOfPasskeyFailure('error', 'rateLimit.exceeded')).toEqual({
      problem: 'rateLimit.exceeded',
    });
  });
});
