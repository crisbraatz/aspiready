export const appLocales = ['en', 'pt-BR', 'es'] as const;

export type AppLocale = (typeof appLocales)[number];

export interface LocaleOptions {
  appLocale: AppLocale;
}

export interface InvitationStrings {
  readonly languageName: string;
  readonly languageLabel: string;
  readonly nameTitle: string;
  readonly nameLabel: string;
  readonly nameContinue: string;
  readonly nameTooLong: string;
  readonly nameRequired: string;
  readonly passkeyTitle: string;
  readonly passkeyCreate: string;
  readonly passkeyBack: string;
  readonly passkeyCancelled: string;
  readonly recoveryKeyTitle: string;
  readonly recoveryKeyCopy: string;
  readonly recoveryKeyCopied: string;
  readonly recoveryKeySaved: string;
  readonly recoveryKeyContinue: string;
  readonly recoveryKeyUnavailable: string;
  readonly doneTitle: string;
  readonly invalidTitle: string;
  readonly expiredTitle: string;
}

export const strings: Readonly<Record<AppLocale, InvitationStrings>> = {
  en: {
    languageName: 'English',
    languageLabel: 'Language',
    nameTitle: "You're invited to set up aspiready",
    nameLabel: 'Your name',
    nameContinue: 'Continue',
    nameTooLong: 'Use 100 characters or fewer.',
    nameRequired: 'Enter your name.',
    passkeyTitle: 'Create your passkey',
    passkeyCreate: 'Create passkey',
    passkeyBack: 'Back',
    passkeyCancelled: 'Passkey creation was cancelled. Nothing was saved. Try again when ready.',
    recoveryKeyTitle: 'Save your recovery key',
    recoveryKeyCopy: 'Copy',
    recoveryKeyCopied: 'Copied',
    recoveryKeySaved: 'I saved my recovery key',
    recoveryKeyContinue: 'Continue',
    recoveryKeyUnavailable:
      "This key can't be shown again. You can create a new one after signing in.",
    doneTitle: 'Your account is ready',
    invalidTitle: "This invitation link isn't valid",
    expiredTitle: 'This invitation has expired',
  },
  'pt-BR': {
    languageName: 'Português (Brasil)',
    languageLabel: 'Idioma',
    nameTitle: 'Você foi convidado para configurar o aspiready',
    nameLabel: 'Seu nome',
    nameContinue: 'Continuar',
    nameTooLong: 'Use no máximo 100 caracteres.',
    nameRequired: 'Informe seu nome.',
    passkeyTitle: 'Crie sua chave de acesso',
    passkeyCreate: 'Criar chave de acesso',
    passkeyBack: 'Voltar',
    passkeyCancelled:
      'A criação da chave de acesso foi cancelada. Nada foi salvo. Tente novamente quando quiser.',
    recoveryKeyTitle: 'Guarde sua chave de recuperação',
    recoveryKeyCopy: 'Copiar',
    recoveryKeyCopied: 'Copiado',
    recoveryKeySaved: 'Guardei minha chave de recuperação',
    recoveryKeyContinue: 'Continuar',
    recoveryKeyUnavailable:
      'Esta chave não pode ser exibida novamente. Você poderá criar uma nova depois de entrar.',
    doneTitle: 'Sua conta está pronta',
    invalidTitle: 'Este link de convite não é válido',
    expiredTitle: 'Este convite expirou',
  },
  es: {
    languageName: 'Español',
    languageLabel: 'Idioma',
    nameTitle: 'Te invitaron a configurar aspiready',
    nameLabel: 'Tu nombre',
    nameContinue: 'Continuar',
    nameTooLong: 'Usa 100 caracteres como máximo.',
    nameRequired: 'Escribe tu nombre.',
    passkeyTitle: 'Crea tu llave de acceso',
    passkeyCreate: 'Crear llave de acceso',
    passkeyBack: 'Atrás',
    passkeyCancelled:
      'Se canceló la creación de la llave de acceso. No se guardó nada. Inténtalo de nuevo cuando quieras.',
    recoveryKeyTitle: 'Guarda tu clave de recuperación',
    recoveryKeyCopy: 'Copiar',
    recoveryKeyCopied: 'Copiada',
    recoveryKeySaved: 'He guardado mi clave de recuperación',
    recoveryKeyContinue: 'Continuar',
    recoveryKeyUnavailable:
      'Esta clave no se puede volver a mostrar. Podrás crear una nueva después de iniciar sesión.',
    doneTitle: 'Tu cuenta está lista',
    invalidTitle: 'Este enlace de invitación no es válido',
    expiredTitle: 'Esta invitación ha caducado',
  },
};
