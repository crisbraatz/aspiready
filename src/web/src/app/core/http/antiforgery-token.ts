import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AntiforgeryService } from '../../api/generated/antiforgery/antiforgery.service';

@Injectable({ providedIn: 'root' })
export class AntiforgeryToken {
  private readonly antiforgery = inject(AntiforgeryService);

  private ready: Promise<unknown> | null = null;

  async ensure(): Promise<void> {
    this.ready ??= firstValueFrom(this.antiforgery.getAntiforgeryToken()).catch(
      (error: unknown) => {
        this.ready = null;
        throw error;
      },
    );

    await this.ready;
  }

  forget(): void {
    this.ready = null;
  }
}
