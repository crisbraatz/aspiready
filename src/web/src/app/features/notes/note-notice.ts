import { Injectable, signal } from '@angular/core';

export type NoteNoticeKind = 'created' | 'saved' | 'deleted' | 'gone';

@Injectable({ providedIn: 'root' })
export class NoteNotice {
  private readonly pending = signal<NoteNoticeKind | null>(null);

  announce(kind: NoteNoticeKind): void {
    this.pending.set(kind);
  }

  take(): NoteNoticeKind | null {
    const kind = this.pending();
    this.pending.set(null);

    return kind;
  }
}
