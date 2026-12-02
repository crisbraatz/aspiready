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
    codeFormat: 'Enter the 6-digit code from your authenticator app.',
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
