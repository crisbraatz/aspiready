import { type AppLocale } from './strings';

export interface ShellStrings {
  readonly accountMenu: string;
  readonly profile: string;
  readonly preferences: string;
  readonly security: string;
  readonly platformAdministration: string;
  readonly signOut: string;
  readonly adminBadge: string;
  readonly backToApp: string;
  readonly switcherChoose: string;
  readonly switcherAll: string;
  readonly drawerLabel: string;
  readonly closeNavigation: string;
  readonly mainNavigation: string;
  readonly sidebarToggle: string;
  readonly expandSidebar: string;
  readonly skipToContent: string;
  readonly openNavigation: string;
  readonly overview: string;
  readonly organizations: string;
  readonly members: string;
  readonly notes: string;
  readonly settings: string;
  readonly platformOrganizations: string;
  readonly platformAccounts: string;
  readonly appearanceLabel: (current: string, next: string) => string;
  readonly appearanceSystem: string;
  readonly appearanceLight: string;
  readonly appearanceDark: string;
  readonly overviewEmptyTitle: string;
  readonly noOrganizationTitle: string;
  readonly noOrganizationPlatformLink: string;
  readonly languageButton: (languageName: string) => string;
  readonly generalRateLimit: string;
}

export const shellStrings: Readonly<Record<AppLocale, ShellStrings>> = {
  en: {
    accountMenu: 'Account menu',
    profile: 'Profile',
    preferences: 'Preferences',
    security: 'Security',
    platformAdministration: 'Platform administration',
    signOut: 'Sign out',
    adminBadge: 'Platform admin',
    backToApp: 'Back to app',
    switcherChoose: 'Choose an organization',
    switcherAll: 'All organizations',
    drawerLabel: 'Navigation',
    closeNavigation: 'Close navigation',
    mainNavigation: 'Main navigation',
    sidebarToggle: 'Sidebar',
    expandSidebar: 'Expand sidebar',
    skipToContent: 'Skip to content',
    openNavigation: 'Open navigation',
    overview: 'Overview',
    organizations: 'Organizations',
    members: 'Members',
    notes: 'Notes',
    settings: 'Settings',
    platformOrganizations: 'Organizations',
    platformAccounts: 'Accounts',
    appearanceLabel: (current, next) => `Appearance: ${current}. Switch to ${next}.`,
    appearanceSystem: 'System',
    appearanceLight: 'Light',
    appearanceDark: 'Dark',
    overviewEmptyTitle: 'Nothing here yet',
    noOrganizationTitle: "You're not part of any organization yet",
    noOrganizationPlatformLink: 'Go to platform administration',
    languageButton: (languageName) => `Language: ${languageName}`,
    generalRateLimit: 'Too many requests at once. You can continue in',
  },
  'pt-BR': {
    accountMenu: 'Menu da conta',
    profile: 'Perfil',
    preferences: 'Preferências',
    security: 'Segurança',
    platformAdministration: 'Administração da plataforma',
    signOut: 'Sair',
    adminBadge: 'Administração da plataforma',
    backToApp: 'Voltar ao app',
    switcherChoose: 'Escolher organização',
    switcherAll: 'Todas as organizações',
    drawerLabel: 'Navegação',
    closeNavigation: 'Fechar navegação',
    mainNavigation: 'Navegação principal',
    sidebarToggle: 'Barra lateral',
    expandSidebar: 'Expandir barra lateral',
    skipToContent: 'Ir para o conteúdo',
    openNavigation: 'Abrir navegação',
    overview: 'Visão geral',
    organizations: 'Organizações',
    members: 'Membros',
    notes: 'Notas',
    settings: 'Configurações',
    platformOrganizations: 'Organizações',
    platformAccounts: 'Contas',
    appearanceLabel: (current, next) => `Aparência: ${current}. Mudar para ${next}.`,
    appearanceSystem: 'Sistema',
    appearanceLight: 'Claro',
    appearanceDark: 'Escuro',
    overviewEmptyTitle: 'Nada por aqui ainda',
    noOrganizationTitle: 'Você ainda não faz parte de nenhuma organização',
    noOrganizationPlatformLink: 'Ir para a administração da plataforma',
    languageButton: (languageName) => `Idioma: ${languageName}`,
    generalRateLimit: 'Muitas solicitações de uma vez. Você pode continuar em',
  },
  es: {
    accountMenu: 'Menú de la cuenta',
    profile: 'Perfil',
    preferences: 'Preferencias',
    security: 'Seguridad',
    platformAdministration: 'Administración de la plataforma',
    signOut: 'Cerrar sesión',
    adminBadge: 'Administración de la plataforma',
    backToApp: 'Volver a la app',
    switcherChoose: 'Elige una organización',
    switcherAll: 'Todas las organizaciones',
    drawerLabel: 'Navegación',
    closeNavigation: 'Cerrar navegación',
    mainNavigation: 'Navegación principal',
    sidebarToggle: 'Barra lateral',
    expandSidebar: 'Expandir barra lateral',
    skipToContent: 'Ir al contenido',
    openNavigation: 'Abrir navegación',
    overview: 'Resumen',
    organizations: 'Organizaciones',
    members: 'Miembros',
    notes: 'Notas',
    settings: 'Ajustes',
    platformOrganizations: 'Organizaciones',
    platformAccounts: 'Cuentas',
    appearanceLabel: (current, next) => `Apariencia: ${current}. Cambiar a ${next}.`,
    appearanceSystem: 'Sistema',
    appearanceLight: 'Claro',
    appearanceDark: 'Oscuro',
    overviewEmptyTitle: 'Aún no hay nada aquí',
    noOrganizationTitle: 'Aún no formas parte de ninguna organización',
    noOrganizationPlatformLink: 'Ir a la administración de la plataforma',
    languageButton: (languageName) => `Idioma: ${languageName}`,
    generalRateLimit: 'Demasiadas solicitudes a la vez. Puedes continuar en',
  },
};
