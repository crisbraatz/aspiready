import { problemOf } from './problem-code-of';
import { ProblemCode } from './problem-messages';
import { serviceFailureOf } from './service-failure';

export interface RateLimitedOutcome {
  readonly kind: 'rateLimited';
  readonly retryAfterSeconds: number | null;
}

export interface FailedOutcome {
  readonly kind: 'failed';
  readonly problemCode: ProblemCode;
}

export function failureOutcomeOf(error: unknown): RateLimitedOutcome | FailedOutcome {
  const problem = problemOf(error);

  if (serviceFailureOf(problem) === 'rateLimited') {
    return { kind: 'rateLimited', retryAfterSeconds: problem?.retryAfterSeconds ?? null };
  }

  return { kind: 'failed', problemCode: problem?.code ?? 'problem.generic' };
}
