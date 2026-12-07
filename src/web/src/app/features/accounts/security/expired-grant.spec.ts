import { describe, expect, it } from 'vitest';

import { ProblemCode } from '../../../core/http/problem-messages';
import { isExpiredGrant } from './expired-grant';

describe('isExpiredGrant', () => {
  it.each<ProblemCode>(['grant.invalid', 'grant.required'])(
    'treats %s as an expired grant',
    (code) => {
      expect(isExpiredGrant(code)).toBe(true);
    },
  );

  it.each<ProblemCode>(['grant.ceremonyFailed', 'problem.generic', 'rateLimit.exceeded'])(
    'does not treat %s as an expired grant',
    (code) => {
      expect(isExpiredGrant(code)).toBe(false);
    },
  );
});
