import { PRODUCT_NAME } from '../../src/app/core/brand/product-name';
import { type AppLocale } from './strings';

export interface DeletionStrings {
  readonly dangerTitle: string;
  readonly dangerBody: string;
  readonly deleteAccount: string;
  readonly blockedTitle: string;
  readonly platformBlocker: string;
  readonly platformLink: string;
  readonly organizationBlocker: (organization: string) => string;
  readonly organizationLink: (organization: string) => string;
  readonly consequencesTitle: string;
  readonly consequencePersonal: string;
  readonly passkeyUse: string;
  readonly confirmTitle: string;
  readonly confirmLabel: string;
  readonly close: string;
  readonly cancel: string;
  readonly signedOutNotice: string;
  readonly confirmationSubject: string;
  readonly adminNoticeSubject: string;
  readonly adminNoticeBody: (organization: string) => string;
}

export const deletionStrings: Readonly<Record<AppLocale, DeletionStrings>> = {
  en: {
    dangerTitle: 'Delete account',
    dangerBody:
      "Your name, e-mail address, photo and sign-in methods are erased. This can't be undone.",
    deleteAccount: 'Delete account',
    blockedTitle: "You can't delete your account yet",
    platformBlocker: 'You are the only platform administrator.',
    platformLink: 'Open platform accounts',
    organizationBlocker: (organization) => `You are the only administrator of ${organization}.`,
    organizationLink: (organization) => `Open ${organization} members`,
    consequencesTitle: 'Delete account',
    consequencePersonal: 'Your name, e-mail address and photo are erased.',
    passkeyUse: 'Confirm with passkey',
    confirmTitle: 'Confirm the deletion',
    confirmLabel: 'Type your e-mail to confirm',
    close: 'Close',
    cancel: 'Cancel',
    signedOutNotice: 'Your account was deleted. Everything linked to it was erased.',
    confirmationSubject: `Your ${PRODUCT_NAME.display} account was deleted`,
    adminNoticeSubject: 'An organization member deleted their account',
    adminNoticeBody: (organization) =>
      `A member of ${organization} on ${PRODUCT_NAME.display} deleted their account and is no longer part of the organization.`,
  },
  'pt-BR': {
    dangerTitle: 'Excluir conta',
    dangerBody:
      'Seu nome, e-mail, foto e métodos de acesso são apagados. Isso não pode ser desfeito.',
    deleteAccount: 'Excluir conta',
    blockedTitle: 'Você ainda não pode excluir sua conta',
    platformBlocker: 'Você é o único administrador da plataforma.',
    platformLink: 'Abrir contas da plataforma',
    organizationBlocker: (organization) => `Você é o único administrador de ${organization}.`,
    organizationLink: (organization) => `Abrir membros de ${organization}`,
    consequencesTitle: 'Excluir conta',
    consequencePersonal: 'Seu nome, e-mail e foto são apagados.',
    passkeyUse: 'Confirmar com passkey',
    confirmTitle: 'Confirme a exclusão',
    confirmLabel: 'Digite seu e-mail para confirmar',
    close: 'Fechar',
    cancel: 'Cancelar',
    signedOutNotice: 'Sua conta foi excluída. Tudo o que estava ligado a ela foi apagado.',
    confirmationSubject: `Sua conta do ${PRODUCT_NAME.display} foi excluída`,
    adminNoticeSubject: 'Um membro de uma organização excluiu a conta',
    adminNoticeBody: (organization) =>
      `Um membro de ${organization} no ${PRODUCT_NAME.display} excluiu a conta e não faz mais parte da organização.`,
  },
  es: {
    dangerTitle: 'Eliminar cuenta',
    dangerBody:
      'Tu nombre, tu correo electrónico, tu foto y tus métodos de acceso se borran. Esto no se puede deshacer.',
    deleteAccount: 'Eliminar cuenta',
    blockedTitle: 'Todavía no puedes eliminar tu cuenta',
    platformBlocker: 'Eres el único administrador de la plataforma.',
    platformLink: 'Abrir las cuentas de la plataforma',
    organizationBlocker: (organization) => `Eres el único administrador de ${organization}.`,
    organizationLink: (organization) => `Abrir los miembros de ${organization}`,
    consequencesTitle: 'Eliminar cuenta',
    consequencePersonal: 'Tu nombre, tu correo electrónico y tu foto se borran.',
    passkeyUse: 'Confirmar con passkey',
    confirmTitle: 'Confirma la eliminación',
    confirmLabel: 'Escribe tu correo electrónico para confirmar',
    close: 'Cerrar',
    cancel: 'Cancelar',
    signedOutNotice: 'Tu cuenta fue eliminada. Todo lo que estaba vinculado a ella se borró.',
    confirmationSubject: `Tu cuenta de ${PRODUCT_NAME.display} fue eliminada`,
    adminNoticeSubject: 'Un miembro de una organización eliminó su cuenta',
    adminNoticeBody: (organization) =>
      `Un miembro de ${organization} en ${PRODUCT_NAME.display} eliminó su cuenta y ya no forma parte de la organización.`,
  },
};
