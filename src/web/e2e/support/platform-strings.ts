import { PRODUCT_NAME } from '../../src/app/core/brand/product-name';
import { type AppLocale } from './strings';

export interface PlatformStrings {
  readonly securityTitle: string;
  readonly securityOrganizationsLink: string;
  readonly securityAccountsLink: string;
  readonly navigationLabel: string;
  readonly badge: string;
  readonly back: string;
  readonly navigationOrganizations: string;
  readonly navigationAccounts: string;
  readonly accountsTitle: string;
  readonly searchLabel: string;
  readonly filterAll: string;
  readonly filterActive: string;
  readonly filterBlocked: string;
  readonly empty: string;
  readonly clearFilters: string;
  readonly active: string;
  readonly blocked: string;
  readonly never: string;
  readonly accountsPagesLabel: string;
  readonly next: string;
  readonly forbiddenTitle: string;
  readonly accountBack: string;
  readonly administratorChip: string;
  readonly sessions: string;
  readonly accountOrganizationsTitle: string;
  readonly accessTitle: string;
  readonly selfReason: string;
  readonly block: string;
  readonly unblock: string;
  readonly administratorMake: string;
  readonly administratorRemove: string;
  readonly messageBlocked: string;
  readonly messageUnblocked: string;
  readonly messageGranted: string;
  readonly messageRevoked: string;
  readonly accountVersionMismatch: string;
  readonly cancel: string;
  readonly blockConfirm: string;
  readonly unblockConfirm: string;
  readonly passkeyConfirm: string;
  readonly codeTitle: string;
  readonly codeLabel: string;
  readonly codeConfirm: string;
  readonly organizationBack: string;
  readonly suspend: string;
  readonly reactivate: string;
  readonly suspendConfirm: string;
  readonly reactivateConfirm: string;
  readonly messageSuspended: string;
  readonly messageReactivated: string;
  readonly statusSuspended: string;
  readonly membersTitle: string;
  readonly invitationsTitle: string;
  readonly invitationExpired: string;
  readonly memberBlocked: string;
  readonly organizationMembersPagesLabel: string;
  readonly blockedSubject: string;
  readonly unblockedSubject: string;
  readonly grantedSubject: string;
  readonly revokedSubject: string;
  readonly suspendedSubject: string;
  readonly reactivatedSubject: string;
  blockTitle(name: string): string;
  unblockTitle(name: string): string;
  grantTitle(name: string): string;
  revokeTitle(name: string): string;
  suspendTitle(name: string): string;
  reactivateTitle(name: string): string;
}

export const platformStrings: Readonly<Record<AppLocale, PlatformStrings>> = {
  en: {
    securityTitle: 'Platform',
    securityOrganizationsLink: 'Organizations',
    securityAccountsLink: 'Accounts',
    navigationLabel: 'Platform',
    badge: 'Platform admin',
    back: 'Back to Security',
    navigationOrganizations: 'Organizations',
    navigationAccounts: 'Accounts',
    accountsTitle: 'Accounts',
    searchLabel: 'Search by name or e-mail',
    filterAll: 'All',
    filterActive: 'Active',
    filterBlocked: 'Blocked',
    empty: 'No accounts match this search.',
    clearFilters: 'Clear filters',
    active: 'Active',
    blocked: 'Blocked',
    never: 'Never',
    accountsPagesLabel: 'Accounts pages',
    next: 'Next',
    forbiddenTitle: "You can't open this page",
    accountBack: 'Back to accounts',
    administratorChip: 'Platform administrator',
    sessions: 'Active sessions',
    accountOrganizationsTitle: 'Organizations',
    accessTitle: 'Access',
    selfReason: "You can't change your own account.",
    block: 'Block account',
    unblock: 'Unblock account',
    administratorMake: 'Make platform administrator',
    administratorRemove: 'Remove platform administrator',
    messageBlocked: 'Account blocked. Every session ended.',
    messageUnblocked: 'Account unblocked.',
    messageGranted: 'Platform administrator added.',
    messageRevoked: 'Platform administrator removed.',
    accountVersionMismatch:
      'Someone else changed this account. We loaded the latest version. Review it and try again.',
    cancel: 'Cancel',
    blockConfirm: 'Block account',
    unblockConfirm: 'Unblock account',
    passkeyConfirm: 'Confirm with passkey',
    codeTitle: 'Enter your code',
    codeLabel: 'Code',
    codeConfirm: 'Confirm',
    organizationBack: 'Back to organizations',
    suspend: 'Suspend organization',
    reactivate: 'Reactivate organization',
    suspendConfirm: 'Suspend organization',
    reactivateConfirm: 'Reactivate organization',
    messageSuspended: 'Organization suspended. Its members lose access from their next request.',
    messageReactivated: 'Organization reactivated.',
    statusSuspended: 'Suspended',
    membersTitle: 'Members',
    invitationsTitle: 'Pending invitations',
    invitationExpired: 'Expired',
    memberBlocked: 'Blocked',
    organizationMembersPagesLabel: 'Members pages',
    blockedSubject: `Your ${PRODUCT_NAME.display} account was blocked`,
    unblockedSubject: `Your ${PRODUCT_NAME.display} account was unblocked`,
    grantedSubject: `Your ${PRODUCT_NAME.display} account is now a platform administrator`,
    revokedSubject: `Your ${PRODUCT_NAME.display} account is no longer a platform administrator`,
    suspendedSubject: `Your organization on ${PRODUCT_NAME.display} was suspended`,
    reactivatedSubject: `Your organization on ${PRODUCT_NAME.display} was reactivated`,
    blockTitle: (name) => `Block ${name}?`,
    unblockTitle: (name) => `Unblock ${name}?`,
    grantTitle: (name) => `Make ${name} a platform administrator?`,
    revokeTitle: (name) => `Remove platform administrator from ${name}?`,
    suspendTitle: (name) => `Suspend ${name}?`,
    reactivateTitle: (name) => `Reactivate ${name}?`,
  },
  'pt-BR': {
    securityTitle: 'Plataforma',
    securityOrganizationsLink: 'Organizações',
    securityAccountsLink: 'Contas',
    navigationLabel: 'Plataforma',
    badge: 'Administração da plataforma',
    back: 'Voltar para Segurança',
    navigationOrganizations: 'Organizações',
    navigationAccounts: 'Contas',
    accountsTitle: 'Contas',
    searchLabel: 'Buscar por nome ou e-mail',
    filterAll: 'Todas',
    filterActive: 'Ativas',
    filterBlocked: 'Bloqueadas',
    empty: 'Nenhuma conta corresponde a esta busca.',
    clearFilters: 'Limpar filtros',
    active: 'Ativa',
    blocked: 'Bloqueada',
    never: 'Nunca',
    accountsPagesLabel: 'Páginas de contas',
    next: 'Próxima',
    forbiddenTitle: 'Você não pode abrir esta página',
    accountBack: 'Voltar para contas',
    administratorChip: 'Administrador da plataforma',
    sessions: 'Sessões ativas',
    accountOrganizationsTitle: 'Organizações',
    accessTitle: 'Acesso',
    selfReason: 'Você não pode alterar a sua própria conta.',
    block: 'Bloquear conta',
    unblock: 'Desbloquear conta',
    administratorMake: 'Tornar administrador da plataforma',
    administratorRemove: 'Remover administrador da plataforma',
    messageBlocked: 'Conta bloqueada. Todas as sessões foram encerradas.',
    messageUnblocked: 'Conta desbloqueada.',
    messageGranted: 'Administrador da plataforma adicionado.',
    messageRevoked: 'Administrador da plataforma removido.',
    accountVersionMismatch:
      'Outra pessoa alterou esta conta. Carregamos a versão mais recente. Revise e tente novamente.',
    cancel: 'Cancelar',
    blockConfirm: 'Bloquear conta',
    unblockConfirm: 'Desbloquear conta',
    passkeyConfirm: 'Confirmar com passkey',
    codeTitle: 'Digite seu código',
    codeLabel: 'Código',
    codeConfirm: 'Confirmar',
    organizationBack: 'Voltar para organizações',
    suspend: 'Suspender organização',
    reactivate: 'Reativar organização',
    suspendConfirm: 'Suspender organização',
    reactivateConfirm: 'Reativar organização',
    messageSuspended:
      'Organização suspensa. Os membros perdem o acesso a partir da próxima requisição.',
    messageReactivated: 'Organização reativada.',
    statusSuspended: 'Suspensa',
    membersTitle: 'Membros',
    invitationsTitle: 'Convites pendentes',
    invitationExpired: 'Expirado',
    memberBlocked: 'Bloqueado',
    organizationMembersPagesLabel: 'Páginas de membros',
    blockedSubject: `Sua conta do ${PRODUCT_NAME.display} foi bloqueada`,
    unblockedSubject: `Sua conta do ${PRODUCT_NAME.display} foi desbloqueada`,
    grantedSubject: `Sua conta do ${PRODUCT_NAME.display} agora é administradora da plataforma`,
    revokedSubject: `Sua conta do ${PRODUCT_NAME.display} deixou de ser administradora da plataforma`,
    suspendedSubject: `Sua organização no ${PRODUCT_NAME.display} foi suspensa`,
    reactivatedSubject: `Sua organização no ${PRODUCT_NAME.display} foi reativada`,
    blockTitle: (name) => `Bloquear ${name}?`,
    unblockTitle: (name) => `Desbloquear ${name}?`,
    grantTitle: (name) => `Tornar ${name} administrador da plataforma?`,
    revokeTitle: (name) => `Remover o papel de administrador da plataforma de ${name}?`,
    suspendTitle: (name) => `Suspender ${name}?`,
    reactivateTitle: (name) => `Reativar ${name}?`,
  },
  es: {
    securityTitle: 'Plataforma',
    securityOrganizationsLink: 'Organizaciones',
    securityAccountsLink: 'Cuentas',
    navigationLabel: 'Plataforma',
    badge: 'Administración de la plataforma',
    back: 'Volver a Seguridad',
    navigationOrganizations: 'Organizaciones',
    navigationAccounts: 'Cuentas',
    accountsTitle: 'Cuentas',
    searchLabel: 'Buscar por nombre o correo electrónico',
    filterAll: 'Todas',
    filterActive: 'Activas',
    filterBlocked: 'Bloqueadas',
    empty: 'Ninguna cuenta coincide con esta búsqueda.',
    clearFilters: 'Borrar filtros',
    active: 'Activa',
    blocked: 'Bloqueada',
    never: 'Nunca',
    accountsPagesLabel: 'Páginas de cuentas',
    next: 'Siguiente',
    forbiddenTitle: 'No puedes abrir esta página',
    accountBack: 'Volver a cuentas',
    administratorChip: 'Administrador de la plataforma',
    sessions: 'Sesiones activas',
    accountOrganizationsTitle: 'Organizaciones',
    accessTitle: 'Acceso',
    selfReason: 'No puedes cambiar tu propia cuenta.',
    block: 'Bloquear cuenta',
    unblock: 'Desbloquear cuenta',
    administratorMake: 'Nombrar administrador de la plataforma',
    administratorRemove: 'Quitar administrador de la plataforma',
    messageBlocked: 'Cuenta bloqueada. Se cerraron todas las sesiones.',
    messageUnblocked: 'Cuenta desbloqueada.',
    messageGranted: 'Administrador de la plataforma añadido.',
    messageRevoked: 'Administrador de la plataforma quitado.',
    accountVersionMismatch:
      'Otra persona cambió esta cuenta. Cargamos la versión más reciente. Revísala e inténtalo de nuevo.',
    cancel: 'Cancelar',
    blockConfirm: 'Bloquear cuenta',
    unblockConfirm: 'Desbloquear cuenta',
    passkeyConfirm: 'Confirmar con passkey',
    codeTitle: 'Introduce tu código',
    codeLabel: 'Código',
    codeConfirm: 'Confirmar',
    organizationBack: 'Volver a organizaciones',
    suspend: 'Suspender organización',
    reactivate: 'Reactivar organización',
    suspendConfirm: 'Suspender organización',
    reactivateConfirm: 'Reactivar organización',
    messageSuspended:
      'Organización suspendida. Sus miembros pierden el acceso desde su próxima solicitud.',
    messageReactivated: 'Organización reactivada.',
    statusSuspended: 'Suspendida',
    membersTitle: 'Miembros',
    invitationsTitle: 'Invitaciones pendientes',
    invitationExpired: 'Caducada',
    memberBlocked: 'Bloqueado',
    organizationMembersPagesLabel: 'Páginas de miembros',
    blockedSubject: `Tu cuenta de ${PRODUCT_NAME.display} fue bloqueada`,
    unblockedSubject: `Tu cuenta de ${PRODUCT_NAME.display} fue desbloqueada`,
    grantedSubject: `Tu cuenta de ${PRODUCT_NAME.display} ahora es administradora de la plataforma`,
    revokedSubject: `Tu cuenta de ${PRODUCT_NAME.display} ya no es administradora de la plataforma`,
    suspendedSubject: `Tu organización en ${PRODUCT_NAME.display} fue suspendida`,
    reactivatedSubject: `Tu organización en ${PRODUCT_NAME.display} fue reactivada`,
    blockTitle: (name) => `¿Bloquear a ${name}?`,
    unblockTitle: (name) => `¿Desbloquear a ${name}?`,
    grantTitle: (name) => `¿Nombrar a ${name} administrador de la plataforma?`,
    revokeTitle: (name) => `¿Quitar a ${name} el rol de administrador de la plataforma?`,
    suspendTitle: (name) => `¿Suspender ${name}?`,
    reactivateTitle: (name) => `¿Reactivar ${name}?`,
  },
};
