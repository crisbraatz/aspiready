import { computed, Signal, signal, WritableSignal } from '@angular/core';
import { FieldTree, form } from '@angular/forms/signals';

export interface TypedEmailModel {
  email: string;
}

export interface TypedEmailForm {
  readonly form: FieldTree<TypedEmailModel>;
  readonly model: WritableSignal<TypedEmailModel>;
  readonly typed: Signal<string>;
  readonly matches: Signal<boolean>;
}

export function typedEmailForm(expected: string): TypedEmailForm {
  const model = signal<TypedEmailModel>({ email: '' });
  const typed = computed(() => model().email.trim());

  return {
    form: form(model),
    model,
    typed,
    matches: computed(
      () => typed() !== '' && typed().toLocaleLowerCase() === expected.trim().toLocaleLowerCase(),
    ),
  };
}
