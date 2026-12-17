import { Clipboard } from '@angular/cdk/clipboard';
import { TextFieldModule } from '@angular/cdk/text-field';
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  OnInit,
  signal,
  viewChild,
} from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { NoteResponse } from '../../../api/generated/model';
import { problemMessage } from '../../../core/http/problem-messages';
import { FocusOnRender } from '../../../shared/focus-on-render/focus-on-render';
import { Icon } from '../../../shared/icon/icon';
import { RateLimitNotice } from '../../../shared/rate-limit-notice/rate-limit-notice';
import { defaultRetrySeconds } from '../../../core/http/default-retry-seconds';
import { ShellPage } from '../../../shared/shell-page/shell-page';
import { OrganizationAccessNotice } from '../../organizations/organization-access-notice';
import { NoteNotice } from '../note-notice';
import { maximumNoteBodyLength, maximumNoteTitleLength, NoteLoadFailure, Notes } from '../notes';
import { NoteModel, noteForm } from './note-form';

type EditorState = 'loading' | 'ready' | 'unavailable' | 'error';

@Component({
  imports: [
    FocusOnRender,
    FormField,
    Icon,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    RateLimitNotice,
    RouterLink,
    ShellPage,
    TextFieldModule,
  ],
  selector: 'app-note-editor-page',
  templateUrl: './note-editor-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NoteEditorPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly notes = inject(Notes);
  private readonly accessNotice = inject(OrganizationAccessNotice);
  private readonly noteNotice = inject(NoteNotice);
  private readonly clipboard = inject(Clipboard);
  private readonly injector = inject(Injector);

  private version: number | string = 0;

  protected readonly organizationId = this.route.snapshot.paramMap.get('organizationId') ?? '';
  protected readonly noteId = this.route.snapshot.paramMap.get('noteId');
  protected readonly editing = this.noteId !== null;
  protected readonly listLink = ['/organizations', this.organizationId, 'notes'];
  protected readonly backLink =
    this.noteId === null ? this.listLink : [...this.listLink, this.noteId];
  protected readonly titleMaximumLength = maximumNoteTitleLength;
  protected readonly bodyMaximumLength = maximumNoteBodyLength;

  protected readonly state = signal<EditorState>(this.editing ? 'loading' : 'ready');
  protected readonly noteTitle = signal<string | null>(null);
  protected readonly note = noteForm({ title: '', body: '' });
  protected readonly working = signal(false);
  protected readonly failure = signal<string | null>(null);
  protected readonly alert = viewChild<ElementRef<HTMLElement>>('alert');
  protected readonly unsavedDraft = signal<NoteModel | null>(null);
  protected readonly draftCopied = signal(false);
  protected readonly rateLimitSeconds = signal<number | null>(null);
  protected readonly titleLength = computed(() => this.note.form.title().value().length);
  protected readonly bodyLength = computed(() => this.note.form.body().value().length);

  ngOnInit(): void {
    if (this.editing) {
      void this.load();
    }
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    const outcome = await this.notes.detail(this.organizationId, this.noteId ?? '');

    if (outcome.kind === 'loaded') {
      await this.show(outcome.value);

      return;
    }

    await this.leaveWith(outcome.kind);
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();

    if (this.working()) {
      return;
    }

    await this.note.submit(() => this.persist());
    this.note.focusFirstError();
  }

  protected copyDraft(): void {
    const draft = this.unsavedDraft();

    if (draft !== null && this.clipboard.copy(`${draft.title}\n\n${draft.body}`)) {
      this.draftCopied.set(true);
    }
  }

  protected clearRateLimit(): void {
    this.rateLimitSeconds.set(null);
  }

  private async persist(): Promise<void> {
    this.working.set(true);
    this.failure.set(null);
    this.rateLimitSeconds.set(null);
    const title = this.note.cleanTitle();
    const body = this.note.model().body;
    const outcome =
      this.noteId === null
        ? await this.notes.create(this.organizationId, title, body)
        : await this.notes.edit(this.organizationId, this.noteId, title, body, this.version);

    switch (outcome.kind) {
      case 'saved':
        this.noteNotice.announce(this.editing ? 'saved' : 'created');
        await this.router.navigate([...this.listLink, outcome.note.noteId]);
        break;
      case 'fieldsRejected':
        this.note.rejectWith(outcome.problems);
        break;
      case 'versionMismatch':
        await this.reloadLatest();
        break;
      case 'noteGone':
      case 'lostAccess':
        await this.leaveWith(outcome.kind);
        break;
      case 'unavailable':
        this.failure.set(problemMessage('organization.unavailable'));
        break;
      case 'rateLimited':
        this.rateLimitSeconds.set(outcome.retryAfterSeconds ?? defaultRetrySeconds);
        break;
      case 'failed':
        this.failure.set(problemMessage(outcome.problemCode));
        break;
    }

    this.working.set(false);
  }

  private async reloadLatest(): Promise<void> {
    const draft = this.note.model();
    const outcome = await this.notes.detail(this.organizationId, this.noteId ?? '');

    if (outcome.kind !== 'loaded') {
      await this.leaveWith(outcome.kind);

      return;
    }

    await this.show(outcome.value);
    this.unsavedDraft.set(draft);
    this.draftCopied.set(false);
    this.failure.set(problemMessage('note.versionMismatch'));
    afterNextRender(() => this.alert()?.nativeElement.focus(), { injector: this.injector });
  }

  private async show(note: NoteResponse): Promise<void> {
    if (!note.canEdit) {
      await this.router.navigate([...this.listLink, note.noteId], { replaceUrl: true });

      return;
    }

    this.version = note.version;
    this.noteTitle.set(note.title);
    this.note.reset({ title: note.title, body: note.body });
    this.state.set('ready');
  }

  private async leaveWith(kind: NoteLoadFailure): Promise<void> {
    switch (kind) {
      case 'lostAccess':
        await this.accessNotice.leave(this.router);
        break;
      case 'noteGone':
        this.noteNotice.announce('gone');
        await this.router.navigate(this.listLink, { replaceUrl: true });
        break;
      case 'unavailable':
        this.state.set('unavailable');
        break;
      case 'failed':
        this.state.set('error');
        break;
    }
  }
}
