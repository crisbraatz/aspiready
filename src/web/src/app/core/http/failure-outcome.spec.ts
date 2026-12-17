import { describe, expect, it } from 'vitest';

import { failureOutcomeOf } from './failure-outcome';
import { ProblemDetailsError } from './problem-details-error';
import { ProblemCode } from './problem-messages';

function problem(
  status: number,
  code: ProblemCode,
  retryAfterSeconds: number | null,
): ProblemDetailsError {
  return new ProblemDetailsError({
    status,
    code,
    fieldErrors: {},
    retryAfterSeconds,
    attemptsRemaining: null,
  });
}

describe('failureOutcomeOf', () => {
  it('reports a rate limit with the seconds to wait', () => {
    const error = problem(429, 'rateLimit.exceeded', 30);

    expect(failureOutcomeOf(error)).toEqual({ kind: 'rateLimited', retryAfterSeconds: 30 });
  });

  it('reports the general rate limit as a rate limit with its wait', () => {
    const error = problem(429, 'rateLimit.general', 42);

    expect(failureOutcomeOf(error)).toEqual({ kind: 'rateLimited', retryAfterSeconds: 42 });
  });

  it('keeps the problem code of any other failure', () => {
    const error = problem(409, 'invitation.changed', null);

    expect(failureOutcomeOf(error)).toEqual({ kind: 'failed', problemCode: 'invitation.changed' });
  });

  it('falls back to the generic problem for unknown errors', () => {
    expect(failureOutcomeOf(new Error('offline'))).toEqual({
      kind: 'failed',
      problemCode: 'problem.generic',
    });
  });
});
