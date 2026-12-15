import { type AppLocale } from './strings';

export interface ProfileStrings {
  readonly accountTitle: string;
  readonly tabsLabel: string;
  readonly profileTab: string;
  readonly preferencesTab: string;
  readonly securityTab: string;
  readonly identityTitle: string;
  readonly nameLabel: string;
  readonly nameSave: string;
  readonly nameSaved: string;
  readonly nameRequired: string;
  readonly changedElsewhere: string;
  readonly emailLabel: string;
  readonly changeEmail: string;
  readonly photoChoose: string;
  readonly photoChange: string;
  readonly photoRemove: string;
  readonly photoSaved: string;
  readonly photoRemoved: string;
  readonly languageTitle: string;
  readonly appearanceTitle: string;
  readonly appearanceSystem: string;
  readonly appearanceLight: string;
  readonly appearanceDark: string;
}

export const profileStrings: Readonly<Record<AppLocale, ProfileStrings>> = {
  en: {
    accountTitle: 'Account',
    tabsLabel: 'Account sections',
    profileTab: 'Profile',
    preferencesTab: 'Preferences',
    securityTab: 'Security',
    identityTitle: 'Identity',
    nameLabel: 'Name',
    nameSave: 'Save',
    nameSaved: 'Name saved.',
    nameRequired: 'Enter your name.',
    changedElsewhere: 'Your profile changed in another tab or on another device.',
    emailLabel: 'E-mail',
    changeEmail: 'Change e-mail',
    photoChoose: 'Choose photo',
    photoChange: 'Change photo',
    photoRemove: 'Remove',
    photoSaved: 'Photo saved.',
    photoRemoved: 'Photo removed.',
    languageTitle: 'Language',
    appearanceTitle: 'Appearance',
    appearanceSystem: 'System',
    appearanceLight: 'Light',
    appearanceDark: 'Dark',
  },
  'pt-BR': {
    accountTitle: 'Conta',
    tabsLabel: 'Seções da conta',
    profileTab: 'Perfil',
    preferencesTab: 'Preferências',
    securityTab: 'Segurança',
    identityTitle: 'Identidade',
    nameLabel: 'Nome',
    nameSave: 'Salvar',
    nameSaved: 'Nome salvo.',
    nameRequired: 'Informe seu nome.',
    changedElsewhere: 'Seu perfil foi alterado em outra aba ou em outro dispositivo.',
    emailLabel: 'E-mail',
    changeEmail: 'Alterar e-mail',
    photoChoose: 'Escolher foto',
    photoChange: 'Trocar foto',
    photoRemove: 'Remover',
    photoSaved: 'Foto salva.',
    photoRemoved: 'Foto removida.',
    languageTitle: 'Idioma',
    appearanceTitle: 'Aparência',
    appearanceSystem: 'Sistema',
    appearanceLight: 'Claro',
    appearanceDark: 'Escuro',
  },
  es: {
    accountTitle: 'Cuenta',
    tabsLabel: 'Secciones de la cuenta',
    profileTab: 'Perfil',
    preferencesTab: 'Preferencias',
    securityTab: 'Seguridad',
    identityTitle: 'Identidad',
    nameLabel: 'Nombre',
    nameSave: 'Guardar',
    nameSaved: 'Nombre guardado.',
    nameRequired: 'Escribe tu nombre.',
    changedElsewhere: 'Tu perfil cambió en otra pestaña o en otro dispositivo.',
    emailLabel: 'Correo electrónico',
    changeEmail: 'Cambiar correo electrónico',
    photoChoose: 'Elegir foto',
    photoChange: 'Cambiar foto',
    photoRemove: 'Quitar',
    photoSaved: 'Foto guardada.',
    photoRemoved: 'Foto eliminada.',
    languageTitle: 'Idioma',
    appearanceTitle: 'Apariencia',
    appearanceSystem: 'Sistema',
    appearanceLight: 'Claro',
    appearanceDark: 'Oscuro',
  },
};
