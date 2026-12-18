import { PRODUCT_NAME } from '../../src/app/core/brand/product-name';
import { type AppLocale } from './strings';

export interface NoteStrings {
  readonly pageTitle: string;
  readonly newNote: string;
  readonly emptyTitle: string;
  readonly emptyAction: string;
  readonly emptyExample: string;
  readonly searchLabel: string;
  readonly noResults: string;
  readonly clearSearch: string;
  readonly newTitle: string;
  readonly editTitle: string;
  readonly titleLabel: string;
  readonly bodyLabel: string;
  readonly save: string;
  readonly cancel: string;
  readonly titleRequired: string;
  readonly edit: string;
  readonly actions: string;
  readonly delete: string;
  readonly historyTitle: string;
  readonly historyCreated: string;
  readonly historyEdited: string;
  readonly noText: string;
  readonly messageCreated: string;
  readonly messageSaved: string;
  readonly messageDeleted: string;
  readonly versionMismatch: string;
  readonly unsavedText: string;
  readonly deleteTitle: string;
  readonly deleteAuthorTold: string;
  readonly goneTitle: string;
  readonly unavailableTitle: string;
  readonly former: string;
  readonly emailSubject: string;
  readonly emailBody: (organization: string) => string;
  readonly found: (count: number) => string;
  readonly truncated: (shown: number, total: number) => string;
  readonly deleteBody: (title: string) => string;
}

export const noteStrings: Readonly<Record<AppLocale, NoteStrings>> = {
  en: {
    pageTitle: 'Notes',
    newNote: 'New note',
    emptyTitle: 'No notes yet',
    emptyAction: 'Write the first note',
    emptyExample:
      'This is an example feature. Remove it before building your product; the README explains how.',
    searchLabel: 'Search by title',
    noResults: 'No notes match your search.',
    clearSearch: 'Clear search',
    newTitle: 'New note',
    editTitle: 'Edit note',
    titleLabel: 'Title',
    bodyLabel: 'Text',
    save: 'Save note',
    cancel: 'Cancel',
    titleRequired: 'Enter a title.',
    edit: 'Edit',
    actions: 'Note actions',
    delete: 'Delete',
    historyTitle: 'History',
    historyCreated: 'created the note',
    historyEdited: 'edited the note',
    noText: 'This note has no text.',
    messageCreated: 'Note created.',
    messageSaved: 'Note saved.',
    messageDeleted: 'Note deleted.',
    versionMismatch:
      'This note changed since you opened it. We loaded the latest version; your changes were not saved.',
    unsavedText: 'Your unsaved text',
    deleteTitle: 'Delete this note?',
    deleteAuthorTold: 'The author will be told by e-mail that an administrator deleted it.',
    goneTitle: "We can't find this note",
    unavailableTitle: 'Notes are temporarily unavailable',
    former: 'Former member',
    emailSubject: 'An administrator deleted a note you wrote',
    emailBody: (organization) =>
      `An administrator of ${organization} on ${PRODUCT_NAME.display} deleted a note you wrote.`,
    found: (count) => (count === 1 ? '1 note found' : `${String(count)} notes found`),
    truncated: (shown, total) => `Showing the latest ${String(shown)} of ${String(total)} changes`,
    deleteBody: (title) => `“${title}” will be deleted permanently.`,
  },
  'pt-BR': {
    pageTitle: 'Notas',
    newNote: 'Nova nota',
    emptyTitle: 'Ainda não há notas',
    emptyAction: 'Escrever a primeira nota',
    emptyExample:
      'Este é um recurso de exemplo. Remova-o antes de construir o seu produto; o README explica como.',
    searchLabel: 'Buscar por título',
    noResults: 'Nenhuma nota corresponde à sua busca.',
    clearSearch: 'Limpar busca',
    newTitle: 'Nova nota',
    editTitle: 'Editar nota',
    titleLabel: 'Título',
    bodyLabel: 'Texto',
    save: 'Salvar nota',
    cancel: 'Cancelar',
    titleRequired: 'Digite um título.',
    edit: 'Editar',
    actions: 'Ações da nota',
    delete: 'Excluir',
    historyTitle: 'Histórico',
    historyCreated: 'criou a nota',
    historyEdited: 'editou a nota',
    noText: 'Esta nota não tem texto.',
    messageCreated: 'Nota criada.',
    messageSaved: 'Nota salva.',
    messageDeleted: 'Nota excluída.',
    versionMismatch:
      'Esta nota mudou desde que você a abriu. Carregamos a versão mais recente; suas alterações não foram salvas.',
    unsavedText: 'Seu texto não salvo',
    deleteTitle: 'Excluir esta nota?',
    deleteAuthorTold: 'O autor será avisado por e-mail de que um administrador a excluiu.',
    goneTitle: 'Não encontramos esta nota',
    unavailableTitle: 'As notas estão temporariamente indisponíveis',
    former: 'Ex-membro',
    emailSubject: 'Um administrador excluiu uma nota sua',
    emailBody: (organization) =>
      `Um administrador de ${organization} no ${PRODUCT_NAME.display} excluiu uma nota que você escreveu.`,
    found: (count) => (count === 1 ? '1 nota encontrada' : `${String(count)} notas encontradas`),
    truncated: (shown, total) =>
      `Mostrando as últimas ${String(shown)} de ${String(total)} alterações`,
    deleteBody: (title) => `“${title}” será excluída permanentemente.`,
  },
  es: {
    pageTitle: 'Notas',
    newNote: 'Nueva nota',
    emptyTitle: 'Aún no hay notas',
    emptyAction: 'Escribir la primera nota',
    emptyExample:
      'Esta es una función de ejemplo. Quítala antes de construir tu producto; el README explica cómo.',
    searchLabel: 'Buscar por título',
    noResults: 'Ninguna nota coincide con tu búsqueda.',
    clearSearch: 'Borrar búsqueda',
    newTitle: 'Nueva nota',
    editTitle: 'Editar nota',
    titleLabel: 'Título',
    bodyLabel: 'Texto',
    save: 'Guardar nota',
    cancel: 'Cancelar',
    titleRequired: 'Escribe un título.',
    edit: 'Editar',
    actions: 'Acciones de la nota',
    delete: 'Eliminar',
    historyTitle: 'Historial',
    historyCreated: 'creó la nota',
    historyEdited: 'editó la nota',
    noText: 'Esta nota no tiene texto.',
    messageCreated: 'Nota creada.',
    messageSaved: 'Nota guardada.',
    messageDeleted: 'Nota eliminada.',
    versionMismatch:
      'Esta nota cambió desde que la abriste. Cargamos la versión más reciente; tus cambios no se guardaron.',
    unsavedText: 'Tu texto sin guardar',
    deleteTitle: '¿Eliminar esta nota?',
    deleteAuthorTold: 'El autor recibirá un correo avisándole de que un administrador la eliminó.',
    goneTitle: 'No encontramos esta nota',
    unavailableTitle: 'Las notas no están disponibles temporalmente',
    former: 'Exmiembro',
    emailSubject: 'Un administrador eliminó una nota tuya',
    emailBody: (organization) =>
      `Un administrador de ${organization} en ${PRODUCT_NAME.display} eliminó una nota que escribiste.`,
    found: (count) => (count === 1 ? '1 nota encontrada' : `${String(count)} notas encontradas`),
    truncated: (shown, total) =>
      `Mostrando los últimos ${String(shown)} de ${String(total)} cambios`,
    deleteBody: (title) => `«${title}» se eliminará de forma permanente.`,
  },
};
