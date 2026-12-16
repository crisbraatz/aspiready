import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { NoteHistoryEntryResponse, NoteResponse } from '../../../api/generated/model';
import { openDialog } from '../../../shared/dialog/open-dialog';
import { DateTimePipe } from '../../../shared/date-time/date-time-pipe';
import { FocusOnRender } from '../../../shared/focus-on-render/focus-on-render';
import { Icon } from '../../../shared/icon/icon';
import { OrganizationPerson } from '../../../shared/organization-person/organization-person';
import { ShellPage } from '../../../shared/shell-page/shell-page';
import { OrganizationAccessNotice } from '../../organizations/organization-access-notice';
import { DeleteNoteDialog } from '../delete-note-dialog/delete-note-dialog';
import {
  DeleteNoteDialogData,
  DeleteNoteDialogResult,
} from '../delete-note-dialog/delete-note-dialog-data';
import { NoteNotice } from '../note-notice';
import { Notes } from '../notes';

type DetailState = 'loading' | 'ready' | 'noteGone' | 'unavailable' | 'error';

function actionText(entry: NoteHistoryEntryResponse): string {
  return entry.action === 'created'
    ? $localize`:@@notes.history.created:created the note`
    : $localize`:@@notes.history.edited:edited the note`;
}

@Component({
  imports: [
    DateTimePipe,
    FocusOnRender,
    Icon,
    MatButtonModule,
    MatMenuModule,
    MatProgressBarModule,
    OrganizationPerson,
    RouterLink,
    ShellPage,
  ],
  selector: 'app-note-detail-page',
  templateUrl: './note-detail-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NoteDetailPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly notes = inject(Notes);
  private readonly accessNotice = inject(OrganizationAccessNotice);
  private readonly noteNotice = inject(NoteNotice);

  protected readonly organizationId = this.route.snapshot.paramMap.get('organizationId') ?? '';
  protected readonly noteId = this.route.snapshot.paramMap.get('noteId') ?? '';
  protected readonly listLink = ['/organizations', this.organizationId, 'notes'];
  protected readonly editLink = [...this.listLink, this.noteId, 'edit'];

  protected readonly state = signal<DetailState>('loading');
  protected readonly note = signal<NoteResponse | null>(null);
  protected readonly message = signal<'created' | 'saved' | null>(null);

  protected readonly history = computed(() =>
    (this.note()?.history ?? []).map((entry) => ({ ...entry, text: actionText(entry) })),
  );
  protected readonly shownChanges = computed(() => this.note()?.history.length ?? 0);
  protected readonly totalChanges = computed(() => Number(this.note()?.historyTotal ?? 0));
  protected readonly messageText = computed(() => {
    switch (this.message()) {
      case 'created':
        return $localize`:@@notes.detail.created:Note created.`;
      case 'saved':
        return $localize`:@@notes.detail.saved:Note saved.`;
      case null:
        return null;
    }
  });

  ngOnInit(): void {
    const notice = this.noteNotice.take();

    if (notice === 'created' || notice === 'saved') {
      this.message.set(notice);
    }

    void this.load();
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    const outcome = await this.notes.detail(this.organizationId, this.noteId);

    switch (outcome.kind) {
      case 'loaded':
        this.note.set(outcome.value);
        this.state.set('ready');
        break;
      case 'lostAccess':
        await this.accessNotice.leave(this.router);
        break;
      case 'noteGone':
      case 'unavailable':
        this.state.set(outcome.kind);
        break;
      case 'failed':
        this.state.set('error');
        break;
    }
  }

  protected async deleteNote(): Promise<void> {
    const note = this.note();

    if (note === null) {
      return;
    }

    const data: DeleteNoteDialogData = {
      organizationId: this.organizationId,
      noteId: note.noteId,
      title: note.title,
      authorIsTold: !note.canEdit && note.author.state !== 'deleted',
    };
    const result = await openDialog<DeleteNoteDialogResult>(this.dialog, DeleteNoteDialog, data);

    switch (result?.kind) {
      case 'deleted':
        this.noteNotice.announce('deleted');
        await this.router.navigate(this.listLink);
        break;
      case 'noteGone':
        this.noteNotice.announce('gone');
        await this.router.navigate(this.listLink);
        break;
      case 'lostAccess':
        await this.accessNotice.leave(this.router);
        break;
      case undefined:
        break;
    }
  }
}
