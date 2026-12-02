import { describe, expect, it } from 'vitest';

import { ProblemDetailsError } from './problem-details-error';
import { ProblemCode } from './problem-messages';
import { serviceFailureOf } from './service-failure';

function problem(status: number, code: ProblemCode): ProblemDetailsError {
  return new ProblemDetailsError({
    status,
    code,
    fieldErrors: {},
    retryAfterSeconds: null,
    attemptsRemaining: null,
  });
}

describe('serviceFailureOf', () => {
  it.each([
    [429, 'problem.generic', 'rateLimited'],
    [400, 'rateLimit.exceeded', 'rateLimited'],
    [503, 'problem.generic', 'unavailable'],
    [500, 'rateLimit.unavailable', 'unavailable'],
    [500, 'problem.generic', 'error'],
  ] as const)('classifies %i %s as %s', (status, code, expected) => {
    expect(serviceFailureOf(problem(status, code))).toBe(expected);
  });

  it('treats a failure without a problem as an error', () => {
    expect(serviceFailureOf(null)).toBe('error');
  });
});
