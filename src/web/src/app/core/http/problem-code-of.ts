import { ProblemDetailsError } from './problem-details-error';
import { ProblemCode } from './problem-messages';

export function problemOf(error: unknown): ProblemDetailsError | null {
  return error instanceof ProblemDetailsError ? error : null;
}

export function problemCodeOf(error: unknown): ProblemCode {
  return problemOf(error)?.code ?? 'problem.generic';
}
