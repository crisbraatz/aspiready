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

export interface AccountStrings {
  readonly signInTitle: string;
  readonly signInSubmit: string;
  readonly signInCancelled: string;
  readonly signInFailed: string;
  readonly signInExpired: string;
  readonly attemptsExhausted: string;
  readonly codeTitle: string;
  readonly codeLabel: string;
  readonly codeVerify: string;
  readonly codeBack: string;
  readonly codeInvalid: string;
  readonly codeFormat: string;
  readonly attemptsLeft: (count: number) => string;
  readonly securityTitle: string;
  readonly signOut: string;
  readonly totpTitle: string;
  readonly totpOn: string;
  readonly totpOff: string;
  readonly turnOn: string;
  readonly turnOff: string;
  readonly devicesTitle: string;
  readonly thisDevice: string;
  readonly endOthers: string;
  readonly endSession: string;
  readonly endSessionLabel: string;
  readonly sessionEnded: string;
  readonly otherSessionsEnded: string;
  readonly goToSecurity: string;
  readonly enableConfirmTitle: string;
  readonly enableScanTitle: string;
  readonly enableDoneTitle: string;
  readonly disableConfirmTitle: string;
  readonly disableCodeTitle: string;
  readonly passkeyUse: string;
  readonly keyLabel: string;
  readonly copyKey: string;
  readonly dialogCancel: string;
  readonly dialogCancelled: string;
  readonly grantExpired: string;
  readonly done: string;
  readonly authenticationRequired: string;
  readonly emailEnabledSubject: string;
  readonly emailDisabledSubject: string;
  readonly emailSecurityLink: string;
}

export const accountStrings: Readonly<Record<AppLocale, AccountStrings>> = {
  en: {
    signInTitle: 'Sign in',
    signInSubmit: 'Sign in with passkey',
    signInCancelled: 'Sign-in was cancelled. Nothing was changed. Try again when ready.',
    signInFailed: "We couldn't sign you in with that passkey. Try again.",
    signInExpired: 'This sign-in step has expired. Sign in with your passkey again.',
    attemptsExhausted: 'Too many wrong codes. Sign in with your passkey again.',
    codeTitle: 'Enter your code',
    codeLabel: 'Code',
    codeVerify: 'Verify',
    codeBack: 'Back',
    codeInvalid: "That code isn't valid. Check your authenticator app and try again.",
    codeFormat: 'Enter the 6‑digit code from your authenticator app.',
    attemptsLeft: (count) => (count === 1 ? '1 attempt left' : `${String(count)} attempts left`),
    securityTitle: 'Security',
    signOut: 'Sign out',
    totpTitle: 'Two-step verification',
    totpOn: 'On',
    totpOff: 'Off',
    turnOn: 'Turn on',
    turnOff: 'Turn off',
    devicesTitle: 'Devices',
    thisDevice: 'This device',
    endOthers: 'End other sessions',
    endSession: 'End',
    endSessionLabel: 'End session:',
    sessionEnded: 'Session ended.',
    otherSessionsEnded: 'Other sessions ended.',
    goToSecurity: 'Go to Security',
    enableConfirmTitle: "Confirm it's you",
    enableScanTitle: 'Scan the QR code',
    enableDoneTitle: 'Two-step verification is on',
    disableConfirmTitle: "Confirm it's you",
    disableCodeTitle: 'Enter your code',
    passkeyUse: 'Use passkey',
    keyLabel: "Can't scan? Enter this key:",
    copyKey: 'Copy key',
    dialogCancel: 'Cancel',
    dialogCancelled:
      'Passkey confirmation was cancelled. Nothing was changed. Try again when ready.',
    grantExpired: 'Your confirmation has expired. Start again.',
    done: 'Done',
    authenticationRequired: 'Sign in to continue.',
    emailEnabledSubject: 'Two-step verification was turned on',
    emailDisabledSubject: 'Two-step verification was turned off',
    emailSecurityLink: 'Review your security settings',
  },
  'pt-BR': {
    signInTitle: 'Entrar',
    signInSubmit: 'Entrar com chave de acesso',
    signInCancelled: 'A entrada foi cancelada. Nada foi alterado. Tente novamente quando quiser.',
    signInFailed: 'Não foi possível entrar com essa chave de acesso. Tente novamente.',
    signInExpired: 'Esta etapa de entrada expirou. Entre novamente com sua chave de acesso.',
    attemptsExhausted: 'Muitos códigos incorretos. Entre novamente com sua chave de acesso.',
    codeTitle: 'Digite seu código',
    codeLabel: 'Código',
    codeVerify: 'Verificar',
    codeBack: 'Voltar',
    codeInvalid: 'Esse código não é válido. Verifique seu app autenticador e tente novamente.',
    codeFormat: 'Digite o código de 6 dígitos do seu app autenticador.',
    attemptsLeft: (count) =>
      count === 1 ? '1 tentativa restante' : `${String(count)} tentativas restantes`,
    securityTitle: 'Segurança',
    signOut: 'Sair',
    totpTitle: 'Verificação em duas etapas',
    totpOn: 'Ativada',
    totpOff: 'Desativada',
    turnOn: 'Ativar',
    turnOff: 'Desativar',
    devicesTitle: 'Dispositivos',
    thisDevice: 'Este dispositivo',
    endOthers: 'Encerrar outras sessões',
    endSession: 'Encerrar',
    endSessionLabel: 'Encerrar sessão:',
    sessionEnded: 'Sessão encerrada.',
    otherSessionsEnded: 'Outras sessões encerradas.',
    goToSecurity: 'Ir para Segurança',
    enableConfirmTitle: 'Confirme que é você',
    enableScanTitle: 'Escaneie o código QR',
    enableDoneTitle: 'A verificação em duas etapas está ativada',
    disableConfirmTitle: 'Confirme que é você',
    disableCodeTitle: 'Digite seu código',
    passkeyUse: 'Usar chave de acesso',
    keyLabel: 'Não consegue escanear? Digite esta chave:',
    copyKey: 'Copiar chave',
    dialogCancel: 'Cancelar',
    dialogCancelled:
      'A confirmação com a chave de acesso foi cancelada. Nada foi alterado. Tente novamente quando quiser.',
    grantExpired: 'Sua confirmação expirou. Comece de novo.',
    done: 'Concluir',
    authenticationRequired: 'Entre para continuar.',
    emailEnabledSubject: 'A verificação em duas etapas foi ativada',
    emailDisabledSubject: 'A verificação em duas etapas foi desativada',
    emailSecurityLink: 'Revisar suas configurações de segurança',
  },
  es: {
    signInTitle: 'Iniciar sesión',
    signInSubmit: 'Iniciar sesión con llave de acceso',
    signInCancelled:
      'Se canceló el inicio de sesión. No se cambió nada. Inténtalo de nuevo cuando quieras.',
    signInFailed: 'No pudimos iniciar tu sesión con esa llave de acceso. Inténtalo de nuevo.',
    signInExpired:
      'Este paso de inicio de sesión ha caducado. Inicia sesión de nuevo con tu llave de acceso.',
    attemptsExhausted:
      'Demasiados códigos incorrectos. Inicia sesión de nuevo con tu llave de acceso.',
    codeTitle: 'Introduce tu código',
    codeLabel: 'Código',
    codeVerify: 'Verificar',
    codeBack: 'Atrás',
    codeInvalid: 'Ese código no es válido. Revisa tu app de autenticación e inténtalo de nuevo.',
    codeFormat: 'Introduce el código de 6 dígitos de tu app de autenticación.',
    attemptsLeft: (count) =>
      count === 1 ? '1 intento restante' : `${String(count)} intentos restantes`,
    securityTitle: 'Seguridad',
    signOut: 'Cerrar sesión',
    totpTitle: 'Verificación en dos pasos',
    totpOn: 'Activada',
    totpOff: 'Desactivada',
    turnOn: 'Activar',
    turnOff: 'Desactivar',
    devicesTitle: 'Dispositivos',
    thisDevice: 'Este dispositivo',
    endOthers: 'Cerrar otras sesiones',
    endSession: 'Cerrar',
    endSessionLabel: 'Cerrar sesión:',
    sessionEnded: 'Sesión cerrada.',
    otherSessionsEnded: 'Otras sesiones cerradas.',
    goToSecurity: 'Ir a Seguridad',
    enableConfirmTitle: 'Confirma que eres tú',
    enableScanTitle: 'Escanea el código QR',
    enableDoneTitle: 'La verificación en dos pasos está activada',
    disableConfirmTitle: 'Confirma que eres tú',
    disableCodeTitle: 'Introduce tu código',
    passkeyUse: 'Usar llave de acceso',
    keyLabel: '¿No puedes escanear? Introduce esta clave:',
    copyKey: 'Copiar clave',
    dialogCancel: 'Cancelar',
    dialogCancelled:
      'Se canceló la confirmación con la llave de acceso. No se cambió nada. Inténtalo de nuevo cuando quieras.',
    grantExpired: 'Tu confirmación ha caducado. Empieza de nuevo.',
    done: 'Listo',
    authenticationRequired: 'Inicia sesión para continuar.',
    emailEnabledSubject: 'La verificación en dos pasos se activó',
    emailDisabledSubject: 'La verificación en dos pasos se desactivó',
    emailSecurityLink: 'Revisa tu configuración de seguridad',
  },
};

export interface RecoveryStrings {
  readonly lostAccess: string;
  readonly emailTitle: string;
  readonly emailLabel: string;
  readonly emailSubmit: string;
  readonly emailFormat: string;
  readonly back: string;
  readonly proofTitle: string;
  readonly codeLabel: string;
  readonly keyLabel: string;
  readonly proofSubmit: string;
  readonly resendLabel: string;
  readonly resendIn: RegExp;
  readonly resendAvailable: string;
  readonly resent: string;
  readonly noKey: string;
  readonly proofInvalid: string;
  readonly codeFormat: string;
  readonly keyFormat: string;
  readonly expired: string;
  readonly supportTitle: string;
  readonly supportLead: string;
  readonly supportEmail: string;
  readonly supportUrl: string;
  readonly supportMessage: string;
  readonly passkeyTitle: string;
  readonly passkeyCreate: string;
  readonly passkeyCreated: string;
  readonly passkeyContinue: string;
  readonly passkeyFinish: string;
  readonly totpTitle: string;
  readonly totpConfirmed: string;
  readonly totpContinue: string;
  readonly totpFinish: string;
  readonly keyTitle: string;
  readonly keyUnavailableTitle: string;
  readonly keySaved: string;
  readonly keyContinue: string;
  readonly doneTitle: string;
  readonly doneGoToSecurity: string;
  readonly emailSubject: string;
  readonly codeLine: RegExp;
  readonly recoveredSubject: string;
  readonly replacedSubject: string;
  readonly keySection: string;
  readonly keyChipSaved: string;
  readonly keyChipNotConfirmed: string;
  readonly keyReminder: string;
  readonly generate: string;
  readonly regenerateTitle: string;
  readonly regenerateUse: string;
  readonly regenerateKeyTitle: string;
  readonly regenerateClose: string;
  readonly regenerateDone: string;
}

const supportEmail = 'support@aspiready.test';
const supportUrl = 'https://help.aspiready.test/contact';

export const recoveryStrings: Readonly<Record<AppLocale, RecoveryStrings>> = {
  en: {
    lostAccess: 'Lost access?',
    emailTitle: 'Recover your account',
    emailLabel: 'E-mail',
    emailSubmit: 'Send code',
    emailFormat: 'Enter a valid e-mail address.',
    back: 'Back to sign in',
    proofTitle: 'Enter your code and key',
    codeLabel: 'Code',
    keyLabel: 'Recovery key',
    proofSubmit: 'Continue',
    resendLabel: 'Send a new code',
    resendIn: /^Send a new code in \d+:\d{2}$/u,
    resendAvailable: 'You can send a new code now.',
    resent: 'If the address belongs to an account, a new code is on its way.',
    noKey: "I don't have my key",
    proofInvalid: 'The code or the recovery key is incorrect.',
    codeFormat: 'Enter the 6‑digit code from your e-mail.',
    keyFormat: 'Enter all 32 characters of your recovery key.',
    expired: 'Your recovery expired. Start again.',
    supportTitle: 'Contact support',
    supportLead: 'To get back into your account, contact the people who run this site.',
    supportEmail,
    supportUrl,
    supportMessage: 'Our team answers on weekdays, usually within one business day.',
    passkeyTitle: 'Create a new passkey',
    passkeyCreate: 'Create passkey',
    passkeyCreated: 'Passkey created',
    passkeyContinue: 'Continue',
    passkeyFinish: 'Finish recovery',
    totpTitle: 'Set up two-step verification',
    totpConfirmed: 'Code confirmed',
    totpContinue: 'Continue',
    totpFinish: 'Finish recovery',
    keyTitle: 'Save your new recovery key',
    keyUnavailableTitle: "Your new key can't be shown again",
    keySaved: 'I saved my recovery key',
    keyContinue: 'Continue',
    doneTitle: "You're back in",
    doneGoToSecurity: 'Go to Security',
    emailSubject: 'Your aspiready recovery code',
    codeLine: /Your code: (\d{6})/u,
    recoveredSubject: 'Your account was recovered',
    replacedSubject: 'Your recovery key was replaced',
    keySection: 'Recovery key',
    keyChipSaved: 'Saved',
    keyChipNotConfirmed: 'Not confirmed',
    keyReminder:
      "You haven't confirmed that you saved your recovery key. Generate a new one and keep it somewhere safe.",
    generate: 'Generate new key',
    regenerateTitle: 'Generate a new recovery key',
    regenerateUse: 'Confirm with passkey',
    regenerateKeyTitle: 'Save your new recovery key',
    regenerateClose: 'Close without saving',
    regenerateDone: 'Done',
  },
  'pt-BR': {
    lostAccess: 'Perdeu o acesso?',
    emailTitle: 'Recupere sua conta',
    emailLabel: 'E-mail',
    emailSubmit: 'Enviar código',
    emailFormat: 'Informe um endereço de e-mail válido.',
    back: 'Voltar para o login',
    proofTitle: 'Informe seu código e sua chave',
    codeLabel: 'Código',
    keyLabel: 'Chave de recuperação',
    proofSubmit: 'Continuar',
    resendLabel: 'Enviar um novo código',
    resendIn: /^Enviar um novo código em \d+:\d{2}$/u,
    resendAvailable: 'Você já pode enviar um novo código.',
    resent: 'Se o endereço pertencer a uma conta, um novo código está a caminho.',
    noKey: 'Não tenho minha chave',
    proofInvalid: 'O código ou a chave de recuperação está incorreto.',
    codeFormat: 'Informe o código de 6 dígitos enviado ao seu e-mail.',
    keyFormat: 'Informe os 32 caracteres da sua chave de recuperação.',
    expired: 'Sua recuperação expirou. Comece de novo.',
    supportTitle: 'Fale com o suporte',
    supportLead: 'Para voltar a acessar sua conta, fale com as pessoas que administram este site.',
    supportEmail,
    supportUrl,
    supportMessage: 'Nossa equipe responde em dias úteis, normalmente em até um dia útil.',
    passkeyTitle: 'Crie uma nova chave de acesso',
    passkeyCreate: 'Criar chave de acesso',
    passkeyCreated: 'Chave de acesso criada',
    passkeyContinue: 'Continuar',
    passkeyFinish: 'Concluir recuperação',
    totpTitle: 'Configure a verificação em duas etapas',
    totpConfirmed: 'Código confirmado',
    totpContinue: 'Continuar',
    totpFinish: 'Concluir recuperação',
    keyTitle: 'Guarde sua nova chave de recuperação',
    keyUnavailableTitle: 'A nova chave não pode ser mostrada de novo',
    keySaved: 'Guardei minha chave de recuperação',
    keyContinue: 'Continuar',
    doneTitle: 'Você voltou',
    doneGoToSecurity: 'Ir para Segurança',
    emailSubject: 'Seu código de recuperação do aspiready',
    codeLine: /Seu código: (\d{6})/u,
    recoveredSubject: 'Sua conta foi recuperada',
    replacedSubject: 'Sua chave de recuperação foi substituída',
    keySection: 'Chave de recuperação',
    keyChipSaved: 'Guardada',
    keyChipNotConfirmed: 'Não confirmada',
    keyReminder:
      'Você não confirmou que guardou sua chave de recuperação. Gere uma nova e guarde-a em um lugar seguro.',
    generate: 'Gerar nova chave',
    regenerateTitle: 'Gerar uma nova chave de recuperação',
    regenerateUse: 'Confirmar com chave de acesso',
    regenerateKeyTitle: 'Guarde sua nova chave de recuperação',
    regenerateClose: 'Fechar sem salvar',
    regenerateDone: 'Concluir',
  },
  es: {
    lostAccess: '¿Perdiste el acceso?',
    emailTitle: 'Recupera tu cuenta',
    emailLabel: 'Correo electrónico',
    emailSubmit: 'Enviar código',
    emailFormat: 'Introduce una dirección de correo electrónico válida.',
    back: 'Volver a iniciar sesión',
    proofTitle: 'Introduce tu código y tu clave',
    codeLabel: 'Código',
    keyLabel: 'Clave de recuperación',
    proofSubmit: 'Continuar',
    resendLabel: 'Enviar un código nuevo',
    resendIn: /^Enviar un código nuevo en \d+:\d{2}$/u,
    resendAvailable: 'Ya puedes enviar un código nuevo.',
    resent: 'Si la dirección pertenece a una cuenta, un código nuevo va en camino.',
    noKey: 'No tengo mi clave',
    proofInvalid: 'El código o la clave de recuperación no es correcto.',
    codeFormat: 'Introduce el código de 6 dígitos de tu correo electrónico.',
    keyFormat: 'Introduce los 32 caracteres de tu clave de recuperación.',
    expired: 'Tu recuperación caducó. Empieza de nuevo.',
    supportTitle: 'Contacta con el soporte',
    supportLead:
      'Para volver a entrar en tu cuenta, contacta con las personas que administran este sitio.',
    supportEmail,
    supportUrl,
    supportMessage: 'Nuestro equipo responde en días hábiles, normalmente en un día hábil.',
    passkeyTitle: 'Crea una nueva llave de acceso',
    passkeyCreate: 'Crear llave de acceso',
    passkeyCreated: 'Llave de acceso creada',
    passkeyContinue: 'Continuar',
    passkeyFinish: 'Finalizar recuperación',
    totpTitle: 'Configura la verificación en dos pasos',
    totpConfirmed: 'Código confirmado',
    totpContinue: 'Continuar',
    totpFinish: 'Finalizar recuperación',
    keyTitle: 'Guarda tu nueva clave de recuperación',
    keyUnavailableTitle: 'Tu nueva clave no se puede mostrar de nuevo',
    keySaved: 'He guardado mi clave de recuperación',
    keyContinue: 'Continuar',
    doneTitle: 'Ya estás de vuelta',
    doneGoToSecurity: 'Ir a Seguridad',
    emailSubject: 'Tu código de recuperación de aspiready',
    codeLine: /Tu código: (\d{6})/u,
    recoveredSubject: 'Tu cuenta fue recuperada',
    replacedSubject: 'Tu clave de recuperación fue reemplazada',
    keySection: 'Clave de recuperación',
    keyChipSaved: 'Guardada',
    keyChipNotConfirmed: 'Sin confirmar',
    keyReminder:
      'No has confirmado que guardaste tu clave de recuperación. Genera una nueva y guárdala en un lugar seguro.',
    generate: 'Generar nueva clave',
    regenerateTitle: 'Generar una nueva clave de recuperación',
    regenerateUse: 'Confirmar con llave de acceso',
    regenerateKeyTitle: 'Guarda tu nueva clave de recuperación',
    regenerateClose: 'Cerrar sin guardar',
    regenerateDone: 'Listo',
  },
};
