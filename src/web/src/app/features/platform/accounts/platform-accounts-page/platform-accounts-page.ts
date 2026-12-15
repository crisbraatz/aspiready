import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleChange, MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';

import { PlatformAccountResponse } from '../../../../api/generated/model';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { AccountPanel } from '../../../../shared/account-panel/account-panel';
import { Chip } from '../../../../shared/chip/chip';
import { DateTimePipe } from '../../../../shared/date-time/date-time-pipe';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { Icon } from '../../../../shared/icon/icon';
import { MemberRow } from '../../../../shared/member-row/member-row';
import { emailParts, MemberRowData } from '../../../../shared/member-row/member-row-data';
import { Pager } from '../../../../shared/pager/pager';
import { PlatformHeader } from '../../platform-header/platform-header';
import { PlatformPageState } from '../../platform-page-state/platform-page-state';
import { platformPageSize } from '../../platform-page';
import { AccountStatusFilter, PlatformAccounts, searchMaximumLength } from '../platform-accounts';

type PageState = 'loading' | 'ready' | 'forbidden' | 'error';

interface AccountRow extends MemberRowData {
  readonly blocked: boolean;
  readonly createdAt: string;
  readonly lastAccessAt: string | null;
}

const searchDebounceMilliseconds = 300;

function statusOf(value: unknown): AccountStatusFilter {
  return value === 'active' || value === 'blocked' ? value : 'all';
}

function pageOf(params: ParamMap): number {
  const value = Number(params.get('page'));

  return Number.isInteger(value) && value > 1 ? value : 1;
}

function toRow(account: PlatformAccountResponse): AccountRow {
  return {
    accountId: account.accountId,
    name: account.name,
    email: account.email,
    emailParts: emailParts(account.email),
    link: ['/platform/accounts', account.accountId],
    blocked: account.status === 'blocked',
    createdAt: account.createdAt,
    lastAccessAt: account.lastAccessAt,
    photoVersion: account.photoVersion,
  };
}

@Component({
  imports: [
    AccountPanel,
    Chip,
    DatePipe,
    DateTimePipe,
    FocusOnRender,
    Icon,
    LanguageSelector,
    MatButtonModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatInputModule,
    MemberRow,
    Pager,
    PlatformHeader,
    PlatformPageState,
  ],
  selector: 'app-platform-accounts-page',
  templateUrl: './platform-accounts-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlatformAccountsPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly accounts = inject(PlatformAccounts);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly localization = inject(LocalizationSettings);
  protected readonly preference = inject(LanguagePreference);

  private debounce: ReturnType<typeof setTimeout> | null = null;
  private latestRequest = 0;

  protected readonly pageSize = platformPageSize;
  protected readonly searchMaximumLength = searchMaximumLength;

  protected readonly state = signal<PageState>('loading');
  protected readonly search = signal('');
  protected readonly searchText = signal('');
  protected readonly status = signal<AccountStatusFilter>('all');
  protected readonly page = signal(1);
  protected readonly total = signal(0);
  protected readonly items = signal<readonly PlatformAccountResponse[]>([]);

  protected readonly rows = computed(() => this.items().map(toRow));
  protected readonly filtered = computed(() => this.search() !== '' || this.status() !== 'all');

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.stopDebounce();
    });
  }

  ngOnInit(): void {
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      this.search.set(params.get('search') ?? '');
      this.status.set(statusOf(params.get('status')));
      this.page.set(pageOf(params));

      if (this.debounce === null) {
        this.searchText.set(this.search());
      }

      void this.load();
    });
  }

  protected async load(): Promise<void> {
    const request = ++this.latestRequest;

    if (this.state() !== 'ready') {
      this.state.set('loading');
    }

    const outcome = await this.accounts.list(this.search(), this.status(), this.page());

    if (request !== this.latestRequest) {
      return;
    }

    if (outcome.kind === 'loaded') {
      this.items.set(outcome.page.items);
      this.page.set(outcome.page.page);
      this.total.set(outcome.page.total);
      this.state.set('ready');
    } else {
      this.state.set(outcome.kind === 'forbidden' ? 'forbidden' : 'error');
    }
  }

  protected searchFor(text: string): void {
    this.searchText.set(text);
    this.stopDebounce();
    this.debounce = setTimeout(() => {
      this.debounce = null;
      void this.navigateWith({ search: this.searchText().trim(), page: 1 }, true);
    }, searchDebounceMilliseconds);
  }

  protected filterByStatus(change: MatButtonToggleChange): Promise<void> {
    return this.navigateWith({ status: statusOf(change.value), page: 1 }, false);
  }

  protected goTo(page: number): Promise<void> {
    return this.navigateWith({ page }, false);
  }

  protected clearFilters(): Promise<void> {
    this.stopDebounce();
    this.searchText.set('');

    return this.navigateWith({ search: '', status: 'all', page: 1 }, false);
  }

  private async navigateWith(
    change: { search?: string; status?: AccountStatusFilter; page: number },
    replaceUrl: boolean,
  ): Promise<void> {
    const search = change.search ?? this.search();
    const status = change.status ?? this.status();

    await this.router.navigate([], {
      relativeTo: this.route,
      replaceUrl,
      queryParams: {
        search: search === '' ? null : search,
        status: status === 'all' ? null : status,
        page: change.page === 1 ? null : change.page,
      },
    });
  }

  private stopDebounce(): void {
    if (this.debounce !== null) {
      clearTimeout(this.debounce);
      this.debounce = null;
    }
  }
}
