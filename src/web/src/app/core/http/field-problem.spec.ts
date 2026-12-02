import { describe, expect, it } from 'vitest';

import { hasFieldProblem } from './field-problem';
import { ProblemDetailsError } from './problem-details-error';

const error = new ProblemDetailsError({
  status: 400,
  code: 'problem.generic',
  fieldErrors: { code: ['totp.code.format'] },
  retryAfterSeconds: null,
  attemptsRemaining: null,
});

describe('hasFieldProblem', () => {
  it('finds a code reported for the field', () => {
    expect(hasFieldProblem(error, 'code', 'totp.code.format')).toBe(true);
  });

  it('ignores other fields and other codes', () => {
    expect(hasFieldProblem(error, 'name', 'totp.code.format')).toBe(false);
    expect(hasFieldProblem(error, 'code', 'totp.codeInvalid')).toBe(false);
  });

  it('ignores errors that are not problem details', () => {
    expect(hasFieldProblem(new Error('x'), 'code', 'totp.code.format')).toBe(false);
  });
});
