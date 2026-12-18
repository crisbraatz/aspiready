import { PRODUCT_NAME } from '../../src/app/core/brand/product-name';
import { type AppLocale } from './strings';

export interface MemberStrings {
  readonly pageTitle: string;
  readonly settings: string;
  readonly back: string;
  readonly invite: string;
  readonly activeTitle: string;
  readonly you: string;
  readonly pendingTitle: string;
  readonly pendingEmpty: string;
  readonly expired: string;
  readonly manage: string;
  readonly blockedTitle: string;
  readonly blockedEmpty: string;
  readonly blockedChip: string;
  readonly menuResend: string;
  readonly menuChange: string;
  readonly menuCancel: string;
  readonly messageRemoved: string;
  readonly messageInvited: string;
  readonly messageResent: string;
  readonly messageChanged: string;
  readonly messageCancelled: string;
  readonly lostAccess: string;
  readonly inviteTitle: string;
  readonly inviteEmailLabel: string;
  readonly inviteRoleAdministrator: string;
  readonly inviteRoleMember: string;
  readonly inviteSubmit: string;
  readonly inviteCancel: string;
  readonly roleAdministrator: string;
  readonly roleMember: string;
  readonly detailBack: string;
  readonly detailRole: string;
  readonly detailStatus: string;
  readonly detailJoined: string;
  readonly statusActive: string;
  readonly statusBlocked: string;
  readonly accessTitle: string;
  readonly selfReason: string;
  readonly changeRole: string;
  readonly block: string;
  readonly unblock: string;
  readonly remove: string;
  readonly roleChanged: string;
  readonly blocked: string;
  readonly unblocked: string;
  readonly goneTitle: string;
  readonly roleTitle: string;
  readonly roleSave: string;
  readonly blockTitle: string;
  readonly blockConfirm: string;
  readonly unblockTitle: string;
  readonly unblockConfirm: string;
  readonly removeTitle: string;
  readonly removeConfirm: string;
  readonly removeKeep: string;
  readonly changeEmailTitle: string;
  readonly changeEmailLabel: string;
  readonly changeEmailSubmit: string;
  readonly cancelInvitationTitle: string;
  readonly cancelInvitationConfirm: string;
  readonly cancelInvitationKeep: string;
  readonly alreadyMember: string;
  readonly alreadyPending: string;
  readonly lastAdministrator: string;
  readonly versionMismatch: string;
  readonly emailFormat: string;
  readonly securityMembersLink: string;
  readonly manageLabelPrefix: string;
  readonly organizationMembersLabelPrefix: string;
  readonly emailSubject: string;
  readonly roleChangedSubject: string;
  readonly blockedSubject: string;
  readonly unblockedSubject: string;
  readonly removedSubject: string;
  invitedTitle(organization: string, role: string): string;
}

export const memberStrings: Readonly<Record<AppLocale, MemberStrings>> = {
  en: {
    pageTitle: 'Members',
    settings: 'Settings',
    back: 'Back to Security',
    invite: 'Invite member',
    activeTitle: 'Active members',
    you: 'You',
    pendingTitle: 'Pending invitations',
    pendingEmpty: 'No pending invitations.',
    expired: 'Expired',
    manage: 'Manage',
    blockedTitle: 'Blocked',
    blockedEmpty: 'No blocked members.',
    blockedChip: 'Blocked',
    menuResend: 'Resend invitation',
    menuChange: 'Change e-mail',
    menuCancel: 'Cancel invitation',
    messageRemoved: 'Member removed.',
    messageInvited: 'Invitation sent.',
    messageResent: 'Invitation sent again.',
    messageChanged: 'Invitation sent to the new address.',
    messageCancelled: 'Invitation cancelled.',
    lostAccess: 'You no longer have access to that organization.',
    inviteTitle: 'Invite member',
    inviteEmailLabel: 'E-mail',
    inviteRoleAdministrator: 'Administrator',
    inviteRoleMember: 'Member',
    inviteSubmit: 'Send invitation',
    inviteCancel: 'Cancel',
    roleAdministrator: 'Administrator',
    roleMember: 'Member',
    detailBack: 'Back to members',
    detailRole: 'Role',
    detailStatus: 'Status',
    detailJoined: 'Joined',
    statusActive: 'Active',
    statusBlocked: 'Blocked',
    accessTitle: 'Access',
    selfReason: "You can't change your own membership. Ask another administrator.",
    changeRole: 'Change role',
    block: 'Block member',
    unblock: 'Unblock member',
    remove: 'Remove from organization',
    roleChanged: 'Role changed.',
    blocked: 'Member blocked.',
    unblocked: 'Member unblocked.',
    goneTitle: "We can't find this member",
    roleTitle: 'Change role',
    roleSave: 'Save role',
    blockTitle: 'Block this member?',
    blockConfirm: 'Block member',
    unblockTitle: 'Unblock this member?',
    unblockConfirm: 'Unblock member',
    removeTitle: 'Remove this member?',
    removeConfirm: 'Remove member',
    removeKeep: 'Keep member',
    changeEmailTitle: 'Change e-mail',
    changeEmailLabel: 'E-mail',
    changeEmailSubmit: 'Send invitation',
    cancelInvitationTitle: 'Cancel this invitation?',
    cancelInvitationConfirm: 'Cancel invitation',
    cancelInvitationKeep: 'Keep invitation',
    alreadyMember: 'This person is already a member of the organization.',
    alreadyPending: 'This e-mail address already has a pending invitation.',
    lastAdministrator:
      'The organization needs at least one active administrator. Make someone else an administrator first.',
    versionMismatch:
      'Someone else changed this member. We loaded the latest version. Review it and try again.',
    emailFormat: 'Enter a valid e-mail address.',
    securityMembersLink: 'Members',
    manageLabelPrefix: 'Manage the invitation for',
    organizationMembersLabelPrefix: 'Members of',
    emailSubject: `You have been invited to join an organization on ${PRODUCT_NAME.display}`,
    roleChangedSubject: 'Your role in an organization has changed',
    blockedSubject: 'Your access to an organization was blocked',
    unblockedSubject: 'Your access to an organization was restored',
    removedSubject: 'You were removed from an organization',
    invitedTitle: (organization, role) => `You're invited to join ${organization} as ${role}`,
  },
  'pt-BR': {
    pageTitle: 'Membros',
    settings: 'Configurações',
    back: 'Voltar para Segurança',
    invite: 'Convidar membro',
    activeTitle: 'Membros ativos',
    you: 'Você',
    pendingTitle: 'Convites pendentes',
    pendingEmpty: 'Nenhum convite pendente.',
    expired: 'Expirado',
    manage: 'Gerenciar',
    blockedTitle: 'Bloqueados',
    blockedEmpty: 'Nenhum membro bloqueado.',
    blockedChip: 'Bloqueado',
    menuResend: 'Reenviar convite',
    menuChange: 'Alterar e-mail',
    menuCancel: 'Cancelar convite',
    messageRemoved: 'Membro removido.',
    messageInvited: 'Convite enviado.',
    messageResent: 'Convite reenviado.',
    messageChanged: 'Convite enviado para o novo endereço.',
    messageCancelled: 'Convite cancelado.',
    lostAccess: 'Você não tem mais acesso a essa organização.',
    inviteTitle: 'Convidar membro',
    inviteEmailLabel: 'E-mail',
    inviteRoleAdministrator: 'Administrador',
    inviteRoleMember: 'Membro',
    inviteSubmit: 'Enviar convite',
    inviteCancel: 'Cancelar',
    roleAdministrator: 'Administrador',
    roleMember: 'Membro',
    detailBack: 'Voltar para membros',
    detailRole: 'Papel',
    detailStatus: 'Situação',
    detailJoined: 'Entrou em',
    statusActive: 'Ativo',
    statusBlocked: 'Bloqueado',
    accessTitle: 'Acesso',
    selfReason: 'Você não pode alterar a sua própria participação. Peça a outro administrador.',
    changeRole: 'Alterar papel',
    block: 'Bloquear membro',
    unblock: 'Desbloquear membro',
    remove: 'Remover da organização',
    roleChanged: 'Papel alterado.',
    blocked: 'Membro bloqueado.',
    unblocked: 'Membro desbloqueado.',
    goneTitle: 'Não encontramos este membro',
    roleTitle: 'Alterar papel',
    roleSave: 'Salvar papel',
    blockTitle: 'Bloquear este membro?',
    blockConfirm: 'Bloquear membro',
    unblockTitle: 'Desbloquear este membro?',
    unblockConfirm: 'Desbloquear membro',
    removeTitle: 'Remover este membro?',
    removeConfirm: 'Remover membro',
    removeKeep: 'Manter membro',
    changeEmailTitle: 'Alterar e-mail',
    changeEmailLabel: 'E-mail',
    changeEmailSubmit: 'Enviar convite',
    cancelInvitationTitle: 'Cancelar este convite?',
    cancelInvitationConfirm: 'Cancelar convite',
    cancelInvitationKeep: 'Manter convite',
    alreadyMember: 'Esta pessoa já é membro da organização.',
    alreadyPending: 'Este endereço de e-mail já tem um convite pendente.',
    lastAdministrator:
      'A organização precisa de pelo menos um administrador ativo. Torne outra pessoa administradora primeiro.',
    versionMismatch:
      'Outra pessoa alterou este membro. Carregamos a versão mais recente. Revise e tente novamente.',
    emailFormat: 'Informe um endereço de e-mail válido.',
    securityMembersLink: 'Membros',
    manageLabelPrefix: 'Gerenciar o convite de',
    organizationMembersLabelPrefix: 'Membros de',
    emailSubject: `Você foi convidado(a) para participar de uma organização no ${PRODUCT_NAME.display}`,
    roleChangedSubject: 'Seu papel em uma organização foi alterado',
    blockedSubject: 'Seu acesso a uma organização foi bloqueado',
    unblockedSubject: 'Seu acesso a uma organização foi restaurado',
    removedSubject: 'Você foi removido de uma organização',
    invitedTitle: (organization, role) =>
      `Você foi convidado para entrar em ${organization} como ${role}`,
  },
  es: {
    pageTitle: 'Miembros',
    settings: 'Ajustes',
    back: 'Volver a Seguridad',
    invite: 'Invitar miembro',
    activeTitle: 'Miembros activos',
    you: 'Tú',
    pendingTitle: 'Invitaciones pendientes',
    pendingEmpty: 'No hay invitaciones pendientes.',
    expired: 'Caducada',
    manage: 'Gestionar',
    blockedTitle: 'Bloqueados',
    blockedEmpty: 'No hay miembros bloqueados.',
    blockedChip: 'Bloqueado',
    menuResend: 'Reenviar invitación',
    menuChange: 'Cambiar correo',
    menuCancel: 'Cancelar invitación',
    messageRemoved: 'Miembro quitado.',
    messageInvited: 'Invitación enviada.',
    messageResent: 'Invitación reenviada.',
    messageChanged: 'Invitación enviada a la nueva dirección.',
    messageCancelled: 'Invitación cancelada.',
    lostAccess: 'Ya no tienes acceso a esa organización.',
    inviteTitle: 'Invitar miembro',
    inviteEmailLabel: 'Correo electrónico',
    inviteRoleAdministrator: 'Administrador',
    inviteRoleMember: 'Miembro',
    inviteSubmit: 'Enviar invitación',
    inviteCancel: 'Cancelar',
    roleAdministrator: 'Administrador',
    roleMember: 'Miembro',
    detailBack: 'Volver a miembros',
    detailRole: 'Rol',
    detailStatus: 'Estado',
    detailJoined: 'Se unió el',
    statusActive: 'Activo',
    statusBlocked: 'Bloqueado',
    accessTitle: 'Acceso',
    selfReason: 'No puedes cambiar tu propia pertenencia. Pídeselo a otro administrador.',
    changeRole: 'Cambiar rol',
    block: 'Bloquear miembro',
    unblock: 'Desbloquear miembro',
    remove: 'Quitar de la organización',
    roleChanged: 'Rol cambiado.',
    blocked: 'Miembro bloqueado.',
    unblocked: 'Miembro desbloqueado.',
    goneTitle: 'No encontramos a este miembro',
    roleTitle: 'Cambiar rol',
    roleSave: 'Guardar rol',
    blockTitle: '¿Bloquear a este miembro?',
    blockConfirm: 'Bloquear miembro',
    unblockTitle: '¿Desbloquear a este miembro?',
    unblockConfirm: 'Desbloquear miembro',
    removeTitle: '¿Quitar a este miembro?',
    removeConfirm: 'Quitar miembro',
    removeKeep: 'Mantener miembro',
    changeEmailTitle: 'Cambiar correo',
    changeEmailLabel: 'Correo electrónico',
    changeEmailSubmit: 'Enviar invitación',
    cancelInvitationTitle: '¿Cancelar esta invitación?',
    cancelInvitationConfirm: 'Cancelar invitación',
    cancelInvitationKeep: 'Mantener invitación',
    alreadyMember: 'Esta persona ya es miembro de la organización.',
    alreadyPending: 'Esta dirección de correo ya tiene una invitación pendiente.',
    lastAdministrator:
      'La organización necesita al menos un administrador activo. Haz administrador a otra persona primero.',
    versionMismatch:
      'Otra persona cambió a este miembro. Cargamos la versión más reciente. Revísala e inténtalo de nuevo.',
    emailFormat: 'Introduce una dirección de correo electrónico válida.',
    securityMembersLink: 'Miembros',
    manageLabelPrefix: 'Gestionar la invitación de',
    organizationMembersLabelPrefix: 'Miembros de',
    emailSubject: `Te han invitado a unirte a una organización en ${PRODUCT_NAME.display}`,
    roleChangedSubject: 'Tu rol en una organización ha cambiado',
    blockedSubject: 'Tu acceso a una organización fue bloqueado',
    unblockedSubject: 'Tu acceso a una organización fue restablecido',
    removedSubject: 'Fuiste eliminado de una organización',
    invitedTitle: (organization, role) => `Te invitaron a unirte a ${organization} como ${role}`,
  },
};
