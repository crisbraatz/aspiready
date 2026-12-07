import { inject, Injectable, LOCALE_ID, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { SupportContactsResponse } from '../../api/generated/model';
import { SupportService } from '../../api/generated/support/support.service';
import { problemOf } from '../../core/http/problem-code-of';
import { ProblemCode } from '../../core/http/problem-messages';
import { ServiceFailure, serviceFailureOf } from '../../core/http/service-failure';
import { toLanguageCode } from '../../core/language/language-code';

export type SupportOutcome = 'ready' | ServiceFailure;

@Injectable({ providedIn: 'root' })
export class SupportContactsLoader {
  private readonly localeId = inject(LOCALE_ID);
  private readonly support = inject(SupportService);

  private readonly contactsSignal = signal<SupportContactsResponse | null>(null);
  private readonly problemCodeSignal = signal<ProblemCode>('problem.generic');

  readonly contacts = this.contactsSignal.asReadonly();
  readonly problemCode = this.problemCodeSignal.asReadonly();

  async load(): Promise<SupportOutcome> {
    try {
      this.contactsSignal.set(
        await firstValueFrom(
          this.support.getSupportContacts({ language: toLanguageCode(this.localeId) }),
        ),
      );

      return 'ready';
    } catch (error) {
      const problem = problemOf(error);
      this.problemCodeSignal.set(problem?.code ?? 'problem.generic');

      return serviceFailureOf(problem);
    }
  }
}
