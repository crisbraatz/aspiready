import { PRODUCT_NAME } from '../../src/app/core/brand/product-name';
import { type AppLocale } from './strings';

export interface OrganizationStrings {
  readonly stepCaption: string;
  readonly configureTitle: string;
  readonly configureNameLabel: string;
  readonly configureSubmit: string;
  readonly configureSkipLogo: string;
  readonly logoChoose: string;
  readonly logoChange: string;
  readonly logoRemove: string;
  readonly logoProcessing: string;
  readonly logoUndecodable: string;
  readonly storageUnavailable: string;
  readonly nameRequired: string;
  readonly nameTooLong: string;
  readonly nameTaken: string;
  readonly versionMismatch: string;
  readonly organizationConfigured: string;
  readonly securityOrganizationsLink: string;
  readonly securityPlatformLink: string;
  readonly organizationsTitle: string;
  readonly statusActive: string;
  readonly statusNeedsConfiguration: string;
  readonly statusPreparing: string;
  readonly settingsTitle: string;
  readonly settingsNameLabel: string;
  readonly settingsNameSave: string;
  readonly settingsNameSaved: string;
  readonly settingsLogoSaved: string;
  readonly settingsLogoRemoved: string;
  readonly platformTitle: string;
  readonly platformBadge: string;
  readonly platformCreate: string;
  readonly platformCreateName: string;
  readonly platformCreateEmail: string;
  readonly platformCreateSubmit: string;
  readonly platformCreated: string;
  readonly platformEmailFormat: string;
  readonly platformManagePrefix: string;
  readonly platformCopyPrefix: string;
  readonly platformCopied: string;
  readonly menuResend: string;
  readonly menuChange: string;
  readonly menuCancel: string;
  readonly resent: string;
  readonly changed: string;
  readonly cancelled: string;
  readonly changeEmailLabel: string;
  readonly changeSubmit: string;
  readonly cancelConfirm: string;
  readonly forbiddenTitle: string;
  readonly signIn: string;
  readonly joinSubmit: string;
  readonly wrongAccountTitle: string;
  readonly signOut: string;
  readonly emailSubject: string;
  invitedTitle(organization: string): string;
  joinTitle(organization: string): string;
}

export const organizationStrings: Readonly<Record<AppLocale, OrganizationStrings>> = {
  en: {
    stepCaption: 'Step 4 of 4',
    configureTitle: 'Set up your organization',
    configureNameLabel: 'Name',
    configureSubmit: 'Save and continue',
    configureSkipLogo: 'Continue without a logo',
    logoChoose: 'Choose image',
    logoChange: 'Change image',
    logoRemove: 'Remove logo',
    logoProcessing: 'Preparing your image…',
    logoUndecodable: "We can't open that image. Choose a JPEG or PNG file.",
    storageUnavailable: 'Image storage is unavailable right now. Try again soon.',
    nameRequired: "Enter the organization's name.",
    nameTooLong: 'Use 100 characters or fewer.',
    nameTaken: 'That name is already in use. Choose another one.',
    versionMismatch:
      'Someone else changed this organization. We loaded the latest version. Review it and try again.',
    organizationConfigured: 'Organization configured.',
    securityOrganizationsLink: 'Open organizations',
    securityPlatformLink: 'Organizations',
    organizationsTitle: 'Organizations',
    statusActive: 'Active',
    statusNeedsConfiguration: 'Needs configuration',
    statusPreparing: 'Preparing',
    settingsTitle: 'Settings',
    settingsNameLabel: 'Organization name',
    settingsNameSave: 'Save name',
    settingsNameSaved: 'Name saved.',
    settingsLogoSaved: 'Logo saved.',
    settingsLogoRemoved: 'Logo removed.',
    platformTitle: 'Organizations',
    platformBadge: 'Platform admin',
    platformCreate: 'Create organization',
    platformCreateName: 'Organization name',
    platformCreateEmail: 'Responsible e-mail',
    platformCreateSubmit: 'Create',
    platformCreated:
      "Organization created. We'll e-mail the invitation as soon as its database is ready.",
    platformEmailFormat: 'Enter a valid e-mail address.',
    platformManagePrefix: 'Manage invitation for',
    platformCopyPrefix: 'Copy database name of',
    platformCopied: 'Database name copied.',
    menuResend: 'Resend invitation',
    menuChange: 'Change e-mail',
    menuCancel: 'Cancel invitation',
    resent: 'Invitation sent again.',
    changed: 'Invitation sent to the new address.',
    cancelled: 'Invitation cancelled.',
    changeEmailLabel: 'Responsible e-mail',
    changeSubmit: 'Send invitation',
    cancelConfirm: 'Cancel invitation',
    forbiddenTitle: "You can't open this page",
    signIn: 'Sign in',
    joinSubmit: 'Join organization',
    wrongAccountTitle: 'This invitation is for a different account',
    signOut: 'Sign out',
    emailSubject: `You have been invited to administer an organization on ${PRODUCT_NAME.display}`,
    invitedTitle: (organization) => `You're invited to administer ${organization}`,
    joinTitle: (organization) => `Join ${organization}`,
  },
  'pt-BR': {
    stepCaption: 'Etapa 4 de 4',
    configureTitle: 'Configure sua organização',
    configureNameLabel: 'Nome',
    configureSubmit: 'Salvar e continuar',
    configureSkipLogo: 'Continuar sem logotipo',
    logoChoose: 'Escolher imagem',
    logoChange: 'Alterar imagem',
    logoRemove: 'Remover logotipo',
    logoProcessing: 'Preparando sua imagem…',
    logoUndecodable: 'Não conseguimos abrir essa imagem. Escolha um arquivo JPEG ou PNG.',
    storageUnavailable:
      'O armazenamento de imagens está indisponível no momento. Tente novamente em breve.',
    nameRequired: 'Informe o nome da organização.',
    nameTooLong: 'Use no máximo 100 caracteres.',
    nameTaken: 'Esse nome já está em uso. Escolha outro.',
    versionMismatch:
      'Outra pessoa alterou esta organização. Carregamos a versão mais recente. Revise e tente novamente.',
    organizationConfigured: 'Organização configurada.',
    securityOrganizationsLink: 'Abrir organizações',
    securityPlatformLink: 'Organizações',
    organizationsTitle: 'Organizações',
    statusActive: 'Ativa',
    statusNeedsConfiguration: 'Requer configuração',
    statusPreparing: 'Preparando',
    settingsTitle: 'Configurações',
    settingsNameLabel: 'Nome da organização',
    settingsNameSave: 'Salvar nome',
    settingsNameSaved: 'Nome salvo.',
    settingsLogoSaved: 'Logotipo salvo.',
    settingsLogoRemoved: 'Logotipo removido.',
    platformTitle: 'Organizações',
    platformBadge: 'Administração da plataforma',
    platformCreate: 'Criar organização',
    platformCreateName: 'Nome da organização',
    platformCreateEmail: 'E-mail do responsável',
    platformCreateSubmit: 'Criar',
    platformCreated:
      'Organização criada. Enviaremos o convite por e-mail assim que o banco de dados estiver pronto.',
    platformEmailFormat: 'Informe um endereço de e-mail válido.',
    platformManagePrefix: 'Gerenciar convite de',
    platformCopyPrefix: 'Copiar o nome do banco de dados de',
    platformCopied: 'Nome do banco de dados copiado.',
    menuResend: 'Reenviar convite',
    menuChange: 'Alterar e-mail',
    menuCancel: 'Cancelar convite',
    resent: 'Convite reenviado.',
    changed: 'Convite enviado para o novo endereço.',
    cancelled: 'Convite cancelado.',
    changeEmailLabel: 'E-mail do responsável',
    changeSubmit: 'Enviar convite',
    cancelConfirm: 'Cancelar convite',
    forbiddenTitle: 'Você não pode abrir esta página',
    signIn: 'Entrar',
    joinSubmit: 'Entrar na organização',
    wrongAccountTitle: 'Este convite é para outra conta',
    signOut: 'Sair',
    emailSubject: `Você foi convidado(a) para administrar uma organização no ${PRODUCT_NAME.display}`,
    invitedTitle: (organization) => `Você foi convidado para administrar ${organization}`,
    joinTitle: (organization) => `Entrar em ${organization}`,
  },
  es: {
    stepCaption: 'Paso 4 de 4',
    configureTitle: 'Configura tu organización',
    configureNameLabel: 'Nombre',
    configureSubmit: 'Guardar y continuar',
    configureSkipLogo: 'Continuar sin logotipo',
    logoChoose: 'Elegir imagen',
    logoChange: 'Cambiar imagen',
    logoRemove: 'Quitar logotipo',
    logoProcessing: 'Preparando tu imagen…',
    logoUndecodable: 'No podemos abrir esa imagen. Elige un archivo JPEG o PNG.',
    storageUnavailable:
      'El almacenamiento de imágenes no está disponible ahora. Inténtalo de nuevo pronto.',
    nameRequired: 'Escribe el nombre de la organización.',
    nameTooLong: 'Usa 100 caracteres como máximo.',
    nameTaken: 'Ese nombre ya está en uso. Elige otro.',
    versionMismatch:
      'Otra persona cambió esta organización. Cargamos la versión más reciente. Revísala e inténtalo de nuevo.',
    organizationConfigured: 'Organización configurada.',
    securityOrganizationsLink: 'Abrir organizaciones',
    securityPlatformLink: 'Organizaciones',
    organizationsTitle: 'Organizaciones',
    statusActive: 'Activa',
    statusNeedsConfiguration: 'Requiere configuración',
    statusPreparing: 'Preparando',
    settingsTitle: 'Ajustes',
    settingsNameLabel: 'Nombre de la organización',
    settingsNameSave: 'Guardar nombre',
    settingsNameSaved: 'Nombre guardado.',
    settingsLogoSaved: 'Logotipo guardado.',
    settingsLogoRemoved: 'Logotipo quitado.',
    platformTitle: 'Organizaciones',
    platformBadge: 'Administración de la plataforma',
    platformCreate: 'Crear organización',
    platformCreateName: 'Nombre de la organización',
    platformCreateEmail: 'Correo del responsable',
    platformCreateSubmit: 'Crear',
    platformCreated:
      'Organización creada. Enviaremos la invitación por correo en cuanto su base de datos esté lista.',
    platformEmailFormat: 'Introduce una dirección de correo electrónico válida.',
    platformManagePrefix: 'Gestionar la invitación de',
    platformCopyPrefix: 'Copiar el nombre de la base de datos de',
    platformCopied: 'Nombre de la base de datos copiado.',
    menuResend: 'Reenviar invitación',
    menuChange: 'Cambiar correo',
    menuCancel: 'Cancelar invitación',
    resent: 'Invitación reenviada.',
    changed: 'Invitación enviada a la nueva dirección.',
    cancelled: 'Invitación cancelada.',
    changeEmailLabel: 'Correo del responsable',
    changeSubmit: 'Enviar invitación',
    cancelConfirm: 'Cancelar invitación',
    forbiddenTitle: 'No puedes abrir esta página',
    signIn: 'Iniciar sesión',
    joinSubmit: 'Unirte a la organización',
    wrongAccountTitle: 'Esta invitación es para otra cuenta',
    signOut: 'Cerrar sesión',
    emailSubject: `Te han invitado a administrar una organización en ${PRODUCT_NAME.display}`,
    invitedTitle: (organization) => `Te invitaron a administrar ${organization}`,
    joinTitle: (organization) => `Unirte a ${organization}`,
  },
};
