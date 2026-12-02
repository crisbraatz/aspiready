import { ProblemDetailsError } from './problem-details-error';
import { ProblemCode } from './problem-messages';

export function hasFieldProblem(error: unknown, field: string, code: ProblemCode): boolean {
  return error instanceof ProblemDetailsError && (error.fieldErrors[field] ?? []).includes(code);
}
