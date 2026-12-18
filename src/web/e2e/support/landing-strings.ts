import { PRODUCT_NAME } from '../../src/app/core/brand/product-name';
import { type AppLocale } from './strings';

export interface LandingStrings {
  readonly pageTitle: string;
  readonly headline: string;
  readonly signIn: string;
  readonly invitationNote: string;
  readonly openMenu: string;
  readonly closeMenu: string;
  readonly menuTitle: string;
  readonly appearance: string;
}

export const landingStrings: Readonly<Record<AppLocale, LandingStrings>> = {
  en: {
    pageTitle: `${PRODUCT_NAME.display} – the SaaS foundation`,
    headline: 'Start your SaaS on a ready foundation',
    signIn: 'Sign in',
    invitationNote: 'Accounts are created by invitation.',
    openMenu: 'Open menu',
    closeMenu: 'Close menu',
    menuTitle: 'Menu',
    appearance: 'Appearance',
  },
  'pt-BR': {
    pageTitle: `${PRODUCT_NAME.display} – a base para o seu SaaS`,
    headline: 'Comece seu SaaS com uma base pronta',
    signIn: 'Entrar',
    invitationNote: 'As contas são criadas por convite.',
    openMenu: 'Abrir menu',
    closeMenu: 'Fechar menu',
    menuTitle: 'Menu',
    appearance: 'Aparência',
  },
  es: {
    pageTitle: `${PRODUCT_NAME.display} – la base para tu SaaS`,
    headline: 'Empieza tu SaaS con una base lista',
    signIn: 'Iniciar sesión',
    invitationNote: 'Las cuentas se crean por invitación.',
    openMenu: 'Abrir menú',
    closeMenu: 'Cerrar menú',
    menuTitle: 'Menú',
    appearance: 'Apariencia',
  },
};
