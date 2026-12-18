import { PRODUCT_NAME } from '../../src/app/core/brand/product-name';
import { type AppLocale } from './strings';

export interface EmailChangeStrings {
  readonly confirmTitle: string;
  readonly passkeyUse: string;
  readonly addressTitle: string;
  readonly addressLabel: string;
  readonly sendCode: string;
  readonly formatError: string;
  readonly sameAddressError: string;
  readonly verifyTitle: string;
  readonly verifyBody: string;
  readonly codeLabel: string;
  readonly codeFormatError: string;
  readonly codeInvalid: string;
  readonly confirm: string;
  readonly cancelChange: string;
  readonly resendIn: RegExp;
  readonly changed: string;
  readonly codeSubject: string;
  readonly inUseSubject: string;
  readonly noticeSubject: string;
  readonly noticeBody: string;
}

export const emailChangeStrings: Readonly<Record<AppLocale, EmailChangeStrings>> = {
  en: {
    confirmTitle: "Confirm it's you",
    passkeyUse: 'Confirm with passkey',
    addressTitle: 'New e-mail address',
    addressLabel: 'New e-mail address',
    sendCode: 'Send code',
    formatError: 'Enter a valid e-mail address.',
    sameAddressError: "That's already your e-mail address. Enter a different one.",
    verifyTitle: 'Check your new address',
    verifyBody:
      'If this address can be used, we sent a 6‑digit code to it. It expires in 15 minutes.',
    codeLabel: 'Code',
    codeFormatError: 'Enter the 6‑digit code from your e-mail.',
    codeInvalid: "That code didn't work. Check it, or ask for a new one.",
    confirm: 'Confirm',
    cancelChange: 'Cancel change',
    resendIn: /Send a new code in \d:\d\d/u,
    changed: 'E-mail changed.',
    codeSubject: `Confirm your new ${PRODUCT_NAME.display} e-mail address`,
    inUseSubject: `About your request to use this e-mail address on ${PRODUCT_NAME.display}`,
    noticeSubject: `The e-mail address of your ${PRODUCT_NAME.display} account was changed`,
    noticeBody: `The e-mail address of your ${PRODUCT_NAME.display} account was changed`,
  },
  'pt-BR': {
    confirmTitle: 'Confirme que é você',
    passkeyUse: 'Confirmar com passkey',
    addressTitle: 'Novo endereço de e-mail',
    addressLabel: 'Novo endereço de e-mail',
    sendCode: 'Enviar código',
    formatError: 'Informe um endereço de e-mail válido.',
    sameAddressError: 'Este já é o seu e-mail. Informe um endereço diferente.',
    verifyTitle: 'Confira seu novo endereço',
    verifyBody:
      'Se este endereço puder ser usado, enviamos um código de 6 dígitos para ele. O código expira em 15 minutos.',
    codeLabel: 'Código',
    codeFormatError: 'Informe o código de 6 dígitos enviado ao seu e-mail.',
    codeInvalid: 'Esse código não funcionou. Confira-o ou peça um novo.',
    confirm: 'Confirmar',
    cancelChange: 'Cancelar alteração',
    resendIn: /Enviar um novo código em \d:\d\d/u,
    changed: 'E-mail alterado.',
    codeSubject: `Confirme seu novo e-mail do ${PRODUCT_NAME.display}`,
    inUseSubject: `Sobre o pedido para usar este e-mail no ${PRODUCT_NAME.display}`,
    noticeSubject: `O e-mail da sua conta do ${PRODUCT_NAME.display} foi alterado`,
    noticeBody: `O e-mail da sua conta do ${PRODUCT_NAME.display} foi alterado`,
  },
  es: {
    confirmTitle: 'Confirma que eres tú',
    passkeyUse: 'Confirmar con passkey',
    addressTitle: 'Nueva dirección de correo electrónico',
    addressLabel: 'Nueva dirección de correo electrónico',
    sendCode: 'Enviar código',
    formatError: 'Introduce una dirección de correo electrónico válida.',
    sameAddressError: 'Ese ya es tu correo electrónico. Introduce una dirección diferente.',
    verifyTitle: 'Revisa tu nueva dirección',
    verifyBody:
      'Si esta dirección se puede usar, le enviamos un código de 6 dígitos. El código caduca en 15 minutos.',
    codeLabel: 'Código',
    codeFormatError: 'Introduce el código de 6 dígitos de tu correo electrónico.',
    codeInvalid: 'Ese código no funcionó. Revísalo o pide uno nuevo.',
    confirm: 'Confirmar',
    cancelChange: 'Cancelar cambio',
    resendIn: /Enviar un código nuevo en \d:\d\d/u,
    changed: 'Correo electrónico cambiado.',
    codeSubject: `Confirma tu nuevo correo electrónico de ${PRODUCT_NAME.display}`,
    inUseSubject: `Sobre la solicitud de usar este correo electrónico en ${PRODUCT_NAME.display}`,
    noticeSubject: `Se cambió el correo electrónico de tu cuenta de ${PRODUCT_NAME.display}`,
    noticeBody: `Se cambió el correo electrónico de tu cuenta de ${PRODUCT_NAME.display}`,
  },
};
