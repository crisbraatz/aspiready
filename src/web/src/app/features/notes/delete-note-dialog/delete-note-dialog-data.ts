export interface DeleteNoteDialogData {
  readonly organizationId: string;
  readonly noteId: string;
  readonly title: string;
  readonly authorIsTold: boolean;
}

export interface DeleteNoteDialogResult {
  readonly kind: 'deleted' | 'noteGone' | 'lostAccess';
}
