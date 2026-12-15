import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../../api/generated/account/account.service';
import { ProfileResponse } from '../../../api/generated/model';
import {
  FailedOutcome,
  failureOutcomeOf,
  RateLimitedOutcome,
} from '../../../core/http/failure-outcome';
import { problemOf } from '../../../core/http/problem-code-of';
import { ProblemCode } from '../../../core/http/problem-messages';
import { versionHeader } from '../../organizations/organizations';
import { accountNameProblemOf } from './account-name';

export type ProfileLoad =
  { readonly kind: 'loaded'; readonly profile: ProfileResponse } | { readonly kind: 'failed' };

export type ChangeNameOutcome =
  | { readonly kind: 'changed' | 'versionMismatch' }
  | { readonly kind: 'nameRejected'; readonly problemCode: ProblemCode }
  | RateLimitedOutcome
  | FailedOutcome;

export type PhotoOutcome =
  { readonly kind: 'saved' | 'versionMismatch' } | RateLimitedOutcome | FailedOutcome;

@Injectable({ providedIn: 'root' })
export class Profile {
  private readonly api = inject(AccountService);

  async load(): Promise<ProfileLoad> {
    try {
      return { kind: 'loaded', profile: await firstValueFrom(this.api.getProfile()) };
    } catch {
      return { kind: 'failed' };
    }
  }

  async changeName(name: string, version: number | string): Promise<ChangeNameOutcome> {
    try {
      await firstValueFrom(this.api.changeName({ name }, { headers: versionHeader(version) }));

      return { kind: 'changed' };
    } catch (error) {
      const nameProblem = accountNameProblemOf(error);

      if (nameProblem !== null) {
        return { kind: 'nameRejected', problemCode: nameProblem };
      }

      return problemOf(error)?.code === 'account.versionMismatch'
        ? { kind: 'versionMismatch' }
        : failureOutcomeOf(error);
    }
  }

  async uploadPhoto(photo: Blob, version: number | string): Promise<PhotoOutcome> {
    try {
      await firstValueFrom(this.api.uploadAccountPhoto(photo, { headers: versionHeader(version) }));

      return { kind: 'saved' };
    } catch (error) {
      return photoFailureOf(error);
    }
  }

  async removePhoto(version: number | string): Promise<PhotoOutcome> {
    try {
      await firstValueFrom(this.api.removeAccountPhoto({ headers: versionHeader(version) }));

      return { kind: 'saved' };
    } catch (error) {
      return photoFailureOf(error);
    }
  }
}

function photoFailureOf(error: unknown): PhotoOutcome {
  return problemOf(error)?.code === 'account.versionMismatch'
    ? { kind: 'versionMismatch' }
    : failureOutcomeOf(error);
}
