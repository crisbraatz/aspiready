import { Injectable } from '@angular/core';

interface PreparedOptions {
  readonly name: string;
  readonly options: PublicKeyCredentialCreationOptionsJSON;
}

@Injectable({ providedIn: 'root' })
export class PasskeyOptionsCache {
  private prepared: PreparedOptions | null = null;
  private preparation: Promise<void> = Promise.resolve();
  private preparingName: string | null = null;

  prepare(
    name: string,
    load: (name: string) => Promise<PublicKeyCredentialCreationOptionsJSON>,
  ): Promise<void> {
    if (this.prepared?.name === name) {
      return Promise.resolve();
    }

    if (this.preparingName === name) {
      return this.preparation;
    }

    this.prepared = null;
    this.preparingName = name;
    const preparation: Promise<void> = load(name).then(
      (options) => {
        if (this.preparation === preparation) {
          this.prepared = { name, options };
          this.preparingName = null;
        }
      },
      () => {
        if (this.preparation === preparation) {
          this.preparingName = null;
        }
      },
    );
    this.preparation = preparation;

    return preparation;
  }

  settled(): Promise<void> {
    return this.preparation;
  }

  take(name: string): PublicKeyCredentialCreationOptionsJSON | null {
    const options = this.prepared?.name === name ? this.prepared.options : null;
    this.prepared = null;

    return options;
  }
}
