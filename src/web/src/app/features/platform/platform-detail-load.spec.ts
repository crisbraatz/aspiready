import { describe, expect, it } from 'vitest';

import { ProblemDetailsError } from '../../core/http/problem-details-error';
import { ProblemCode } from '../../core/http/problem-messages';
import { detailLoadFailureOf, failedStateOf } from './platform-detail-load';

function problem(status: number, code: ProblemCode): ProblemDetailsError {
  return new ProblemDetailsError({
    status,
    code,
    fieldErrors: {},
    retryAfterSeconds: null,
    attemptsRemaining: null,
  });
}

describe('detailLoadFailureOf', () => {
  it('reads a 403 as forbidden whatever its code', () => {
    const error = problem(403, 'authorization.forbidden');

    expect(detailLoadFailureOf(error, 'account.notFound')).toEqual({ kind: 'forbidden' });
  });

  it('reads the not found code of the resource as not found', () => {
    const error = problem(404, 'organization.notFound');

    expect(detailLoadFailureOf(error, 'organization.notFound')).toEqual({ kind: 'notFound' });
  });

  it('does not read the not found code of another resource as not found', () => {
    const error = problem(404, 'account.notFound');

    expect(detailLoadFailureOf(error, 'organization.notFound')).toEqual({ kind: 'failed' });
  });

  it('reads anything else as a failure', () => {
    expect(detailLoadFailureOf(new Error('offline'), 'account.notFound')).toEqual({
      kind: 'failed',
    });
  });
});

describe('failedStateOf', () => {
  it.each([
    ['forbidden', 'forbidden'],
    ['notFound', 'notFound'],
    ['failed', 'error'],
  ] as const)('turns %s into the %s page state', (kind, state) => {
    expect(failedStateOf({ kind })).toBe(state);
  });
});
