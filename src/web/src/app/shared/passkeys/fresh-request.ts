interface PreparedRequest<T> {
  readonly key: string;
  readonly requestedAt: number;
  readonly result: Promise<T>;
}

const freshnessMilliseconds = 4 * 60 * 1000;

export class FreshRequest<T> {
  private prepared: PreparedRequest<T> | null = null;

  prepare(key: string, request: () => Promise<T>): void {
    if (this.freshFor(key) !== null) {
      return;
    }

    const prepared: PreparedRequest<T> = { key, requestedAt: Date.now(), result: request() };
    this.prepared = prepared;
    void prepared.result.catch(() => {
      if (this.prepared === prepared) {
        this.prepared = null;
      }
    });
  }

  take(key: string, request: () => Promise<T>): Promise<T> {
    const fresh = this.freshFor(key);
    this.prepared = null;

    return fresh?.result ?? request();
  }

  clear(): void {
    this.prepared = null;
  }

  private freshFor(key: string): PreparedRequest<T> | null {
    const prepared = this.prepared;

    return prepared?.key === key && Date.now() - prepared.requestedAt <= freshnessMilliseconds
      ? prepared
      : null;
  }
}
