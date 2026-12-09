import { HttpContext } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { MyOrganizationResponse, OrganizationResponse } from '../../api/generated/model';
import { OrganizationsService } from '../../api/generated/organizations/organizations.service';
import { skipAuthenticationRedirect } from '../../core/auth/authentication-redirect-interceptor';
import {
  FailedOutcome,
  failureOutcomeOf,
  RateLimitedOutcome,
} from '../../core/http/failure-outcome';
import { problemOf } from '../../core/http/problem-code-of';
import { ProblemCode } from '../../core/http/problem-messages';
import { organizationNameProblemOf } from '../../shared/organization-name/organization-name';

export type OrganizationLoad =
  | { readonly kind: 'loaded'; readonly organization: OrganizationResponse }
  | { readonly kind: 'notFound' | 'forbidden' | 'failed' };

export type ConfigureOutcome =
  | { readonly kind: 'configured' | 'alreadyConfigured' }
  | { readonly kind: 'nameRejected'; readonly problemCode: ProblemCode }
  | RateLimitedOutcome
  | FailedOutcome;

export type RenameOutcome =
  | { readonly kind: 'renamed' | 'versionMismatch' }
  | { readonly kind: 'nameRejected'; readonly problemCode: ProblemCode }
  | RateLimitedOutcome
  | FailedOutcome;

export type LogoOutcome =
  { readonly kind: 'saved' | 'versionMismatch' } | RateLimitedOutcome | FailedOutcome;

const ifMatchHeader = 'If-Match';

@Injectable({ providedIn: 'root' })
export class Organizations {
  private readonly api = inject(OrganizationsService);

  async list(): Promise<readonly MyOrganizationResponse[] | null> {
    try {
      const response = await firstValueFrom(
        this.api.listMyOrganizations({
          context: new HttpContext().set(skipAuthenticationRedirect, true),
        }),
      );

      return response.items;
    } catch {
      return null;
    }
  }

  async findNeedingConfiguration(): Promise<MyOrganizationResponse | null> {
    const organizations = await this.list();

    return (
      organizations?.find(
        (organization) =>
          organization.role === 'administrator' &&
          organization.needsConfiguration &&
          organization.ready,
      ) ?? null
    );
  }

  async load(organizationId: string): Promise<OrganizationLoad> {
    try {
      return {
        kind: 'loaded',
        organization: await firstValueFrom(this.api.getOrganization(organizationId)),
      };
    } catch (error) {
      const status = problemOf(error)?.status;

      if (status === 404) {
        return { kind: 'notFound' };
      }

      return status === 403 ? { kind: 'forbidden' } : { kind: 'failed' };
    }
  }

  async configure(organizationId: string, name: string): Promise<ConfigureOutcome> {
    try {
      await firstValueFrom(this.api.configureOrganization(organizationId, { name }));

      return { kind: 'configured' };
    } catch (error) {
      const problem = problemOf(error);
      const nameProblem = organizationNameProblemOf(error);

      if (nameProblem !== null) {
        return { kind: 'nameRejected', problemCode: nameProblem };
      }

      return problem?.code === 'organization.alreadyConfigured'
        ? { kind: 'alreadyConfigured' }
        : failureOutcomeOf(error);
    }
  }

  async rename(
    organizationId: string,
    name: string,
    version: number | string,
  ): Promise<RenameOutcome> {
    try {
      await firstValueFrom(
        this.api.renameOrganization(organizationId, { name }, { headers: versionHeader(version) }),
      );

      return { kind: 'renamed' };
    } catch (error) {
      const problem = problemOf(error);
      const nameProblem = organizationNameProblemOf(error);

      if (nameProblem !== null) {
        return { kind: 'nameRejected', problemCode: nameProblem };
      }

      return problem?.code === 'organization.versionMismatch'
        ? { kind: 'versionMismatch' }
        : failureOutcomeOf(error);
    }
  }

  async uploadLogo(
    organizationId: string,
    logo: Blob,
    version: number | string,
  ): Promise<LogoOutcome> {
    try {
      await firstValueFrom(
        this.api.uploadOrganizationLogo(organizationId, logo, { headers: versionHeader(version) }),
      );

      return { kind: 'saved' };
    } catch (error) {
      return logoFailureOf(error);
    }
  }

  async removeLogo(organizationId: string, version: number | string): Promise<LogoOutcome> {
    try {
      await firstValueFrom(
        this.api.removeOrganizationLogo(organizationId, { headers: versionHeader(version) }),
      );

      return { kind: 'saved' };
    } catch (error) {
      return logoFailureOf(error);
    }
  }
}

export function versionHeader(version: number | string): Record<string, string> {
  return { [ifMatchHeader]: String(version) };
}

function logoFailureOf(error: unknown): LogoOutcome {
  return problemOf(error)?.code === 'organization.versionMismatch'
    ? { kind: 'versionMismatch' }
    : failureOutcomeOf(error);
}
