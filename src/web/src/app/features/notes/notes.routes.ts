import { Routes } from '@angular/router';

import { signedInGuard } from '../../core/auth/signed-in-guard';
import { organizationSetupGuard } from '../organizations/organization-setup-guard';

const guards = [signedInGuard, organizationSetupGuard];

export const notesRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: $localize`:@@notes.pageTitle:Notes – aspiready`,
    canActivate: guards,
    loadComponent: () => import('./notes-page/notes-page').then((m) => m.NotesPage),
  },
  {
    path: 'new',
    title: $localize`:@@notes.new.pageTitle:New note – aspiready`,
    canActivate: guards,
    loadComponent: () =>
      import('./note-editor-page/note-editor-page').then((m) => m.NoteEditorPage),
  },
  {
    path: ':noteId',
    pathMatch: 'full',
    title: $localize`:@@notes.detail.pageTitle:Note – aspiready`,
    canActivate: guards,
    loadComponent: () =>
      import('./note-detail-page/note-detail-page').then((m) => m.NoteDetailPage),
  },
  {
    path: ':noteId/edit',
    title: $localize`:@@notes.edit.pageTitle:Edit note – aspiready`,
    canActivate: guards,
    loadComponent: () =>
      import('./note-editor-page/note-editor-page').then((m) => m.NoteEditorPage),
  },
  { path: '**', redirectTo: '' },
];
