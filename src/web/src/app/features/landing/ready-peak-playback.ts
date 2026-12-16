import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class ReadyPeakPlayback {
  private played = false;

  claim(): boolean {
    const first = !this.played;
    this.played = true;

    return first;
  }
}
