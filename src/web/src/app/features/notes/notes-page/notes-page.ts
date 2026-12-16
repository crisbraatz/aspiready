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
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';

import { MyOrganizationResponse, NoteSummaryResponse } from '../../../api/generated/model';
import { DateTimePipe } from '../../../shared/date-time/date-time-pipe';
import { FocusOnRender } from '../../../shared/focus-on-render/focus-on-render';
import { Icon } from '../../../shared/icon/icon';
import { OrganizationLogo } from '../../../shared/organization-logo/organization-logo';
import { OrganizationPerson } from '../../../shared/organization-person/organization-person';
import { Pager } from '../../../shared/pager/pager';
import { ShellPage } from '../../../shared/shell-page/shell-page';
import { OrganizationAccessNotice } from '../../organizations/organization-access-notice';
import { Organizations } from '../../organizations/organizations';
import { NoteNotice } from '../note-notice';
import { maximumNoteSearchLength, Notes, notesPageSize } from '../notes';

type PageState = 'loading' | 'ready' | 'unavailable' | 'error';

type PageMessage = 'deleted' | 'gone';

const searchDebounceMilliseconds = 300;

function pageOf(params: ParamMap): number {
  const value = Number(params.get('page'));

  return Number.isInteger(value) && value > 1 ? value : 1;
}

@Component({
  imports: [
    DateTimePipe,
    FocusOnRender,
    Icon,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    OrganizationLogo,
    OrganizationPerson,
    Pager,
    RouterLink,
    ShellPage,
  ],
  selector: 'app-notes-page',
  templateUrl: './notes-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotesPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly organizations = inject(Organizations);
  private readonly notes = inject(Notes);
  private readonly accessNotice = inject(OrganizationAccessNotice);
  private readonly noteNotice = inject(NoteNotice);

  private debounce: ReturnType<typeof setTimeout> | null = null;
  private latestRequest = 0;

  protected readonly pageSize = notesPageSize;
  protected readonly searchMaximumLength = maximumNoteSearchLength;
  protected readonly organizationId = this.route.snapshot.paramMap.get('organizationId') ?? '';
  protected readonly newNoteLink = ['/organizations', this.organizationId, 'notes', 'new'];

  protected readonly state = signal<PageState>('loading');
  protected readonly organization = signal<MyOrganizationResponse | null>(null);
  protected readonly search = signal('');
  protected readonly searchText = signal('');
  protected readonly page = signal(1);
  protected readonly total = signal(0);
  protected readonly items = signal<readonly NoteSummaryResponse[]>([]);
  protected readonly message = signal<PageMessage | null>(null);

  protected readonly empty = computed(() => this.total() === 0 && this.search() === '');
  protected readonly messageText = computed(() => {
    switch (this.message()) {
      case 'deleted':
        return $localize`:@@notes.message.deleted:Note deleted.`;
      case 'gone':
        return $localize`:@@notes.message.gone:That note no longer exists.`;
      case null:
        return null;
    }
  });

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.stopDebounce();
    });
  }

  ngOnInit(): void {
    const notice = this.noteNotice.take();

    if (notice === 'deleted' || notice === 'gone') {
      this.message.set(notice);
    }

    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      this.search.set(params.get('search') ?? '');
      this.page.set(pageOf(params));

      if (this.debounce === null) {
        this.searchText.set(this.search());
      }

      void this.load();
    });
  }

  protected noteLink(note: NoteSummaryResponse): string[] {
    return ['/organizations', this.organizationId, 'notes', note.noteId];
  }

  protected async load(): Promise<void> {
    const request = ++this.latestRequest;

    if (this.state() !== 'ready') {
      this.state.set('loading');
    }

    const [organizations, outcome] = await Promise.all([
      this.organization() === null ? this.organizations.list() : null,
      this.notes.list(this.organizationId, this.search(), this.page()),
    ]);

    if (request !== this.latestRequest) {
      return;
    }

    const organization = organizations?.find((item) => item.organizationId === this.organizationId);

    if (outcome.kind === 'lostAccess' || (organizations !== null && organization === undefined)) {
      await this.accessNotice.leave(this.router);

      return;
    }

    if (organization !== undefined) {
      this.organization.set(organization);
    }

    switch (outcome.kind) {
      case 'loaded':
        this.items.set(outcome.value.items);
        this.page.set(outcome.value.page);
        this.total.set(outcome.value.total);
        this.state.set('ready');
        break;
      case 'unavailable':
        this.state.set('unavailable');
        break;
      case 'noteGone':
      case 'failed':
        this.state.set('error');
        break;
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

  protected goTo(page: number): Promise<void> {
    return this.navigateWith({ page }, false);
  }

  protected clearSearch(): Promise<void> {
    this.stopDebounce();
    this.searchText.set('');

    return this.navigateWith({ search: '', page: 1 }, false);
  }

  private async navigateWith(
    change: { search?: string; page: number },
    replaceUrl: boolean,
  ): Promise<void> {
    const search = change.search ?? this.search();

    await this.router.navigate([], {
      relativeTo: this.route,
      replaceUrl,
      queryParams: {
        search: search === '' ? null : search,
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
