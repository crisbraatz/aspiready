import { ProblemDetailsError } from './problem-details-error';

export type ServiceFailure = 'rateLimited' | 'unavailable' | 'error';

export function serviceFailureOf(problem: ProblemDetailsError | null): ServiceFailure {
  if (problem === null) {
    return 'error';
  }

  if (problem.status === 429 || problem.code === 'rateLimit.exceeded') {
    return 'rateLimited';
  }

  return problem.status === 503 || problem.code === 'rateLimit.unavailable'
    ? 'unavailable'
    : 'error';
}
