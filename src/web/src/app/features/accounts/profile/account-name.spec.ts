import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { describe, expect, it } from 'vitest';

import { ProblemDetailsError } from '../../../core/http/problem-details-error';
import { accountNameForm, accountNameProblemOf } from './account-name';

function problem(status: number, code: string): ProblemDetailsError {
  return ProblemDetailsError.fromResponse(
    new HttpErrorResponse({ status, headers: new HttpHeaders(), error: { code } }),
  );
}

describe('accountNameProblemOf', () => {
  it('reads the account name problems', () => {
    expect(accountNameProblemOf(problem(400, 'account.name.tooLong'))).toBe('account.name.tooLong');
  });

  it('ignores organization name problems', () => {
    expect(accountNameProblemOf(problem(409, 'organization.name.taken'))).toBeNull();
  });
});

describe('accountNameForm', () => {
  it('rejects a name over 100 characters after a submit', async () => {
    const name = TestBed.runInInjectionContext(() => accountNameForm('a'.repeat(101)));

    name.submit(() => Promise.resolve());
    await Promise.resolve();

    expect(name.errorMessage()).not.toBeNull();
  });
});
