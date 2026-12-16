import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';

import { FocusOnRender } from '../../../shared/focus-on-render/focus-on-render';

export type PlatformPageStateKind = 'loading' | 'forbidden' | 'notFound' | 'error';

export type PlatformSubject = 'organizations' | 'organization' | 'accounts' | 'account';

interface GoneTexts {
  readonly title: string;
  readonly back: string;
  readonly link: string;
}

interface SubjectTexts {
  readonly loading: string;
  readonly forbiddenBody: string;
  readonly errorTitle: string;
  readonly gone?: GoneTexts;
}

const organizationsForbiddenBody = $localize`:@@platform.organizations.forbidden.body:Only platform administrators can manage the organizations of this installation.`;
const accountsForbiddenBody = $localize`:@@platform.accounts.forbidden.body:Only platform administrators can manage the accounts of this installation.`;

const texts: Readonly<Record<PlatformSubject, SubjectTexts>> = {
  organizations: {
    loading: $localize`:@@platform.organizations.loading:Loading organizations…`,
    forbiddenBody: organizationsForbiddenBody,
    errorTitle: $localize`:@@platform.organizations.error.title:We can't load the organizations`,
  },
  organization: {
    loading: $localize`:@@platform.organization.loading:Loading the organization…`,
    forbiddenBody: organizationsForbiddenBody,
    errorTitle: $localize`:@@platform.organization.error.title:We can't load this organization`,
    gone: {
      title: $localize`:@@platform.organization.gone.title:We can't find this organization`,
      back: $localize`:@@platform.organization.gone.back:Back to organizations`,
      link: '/platform/organizations',
    },
  },
  accounts: {
    loading: $localize`:@@platform.accounts.loading:Loading accounts…`,
    forbiddenBody: accountsForbiddenBody,
    errorTitle: $localize`:@@platform.accounts.error.title:We can't load the accounts`,
  },
  account: {
    loading: $localize`:@@platform.account.loading:Loading the account…`,
    forbiddenBody: accountsForbiddenBody,
    errorTitle: $localize`:@@platform.account.error.title:We can't load this account`,
    gone: {
      title: $localize`:@@platform.account.gone.title:We can't find this account`,
      back: $localize`:@@platform.account.gone.back:Back to accounts`,
      link: '/platform/accounts',
    },
  },
};

@Component({
  imports: [FocusOnRender, MatButtonModule, MatProgressBarModule, RouterLink],
  selector: 'app-platform-page-state',
  templateUrl: './platform-page-state.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'contents' },
})
export class PlatformPageState {
  readonly state = input.required<PlatformPageStateKind>();
  readonly subject = input.required<PlatformSubject>();
  readonly titled = input(true);
  readonly retry = output();

  protected readonly text = computed(() => texts[this.subject()]);
}
