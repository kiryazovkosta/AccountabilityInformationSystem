import { computed, Injectable, signal } from '@angular/core';

/** After this time a pending request is no longer "just loading": tell the user why it takes long. */
export const SLOW_REQUEST_MS = 3000;

/**
 * Knows whether the user is waiting for a slow API. The free Azure SQL database pauses when nobody uses it,
 * and the first request then takes up to a minute.
 */
@Injectable({ providedIn: 'root' })
export class ServerStatusService {
  private readonly slowCount = signal(0);
  readonly isSlow = computed(() => this.slowCount() > 0);

  /** Starts watching one piece of work. Call the returned function when it ends. */
  track(): () => void {
    let slow = false;
    let done = false;
    const timer = setTimeout(() => {
      slow = true;
      this.slowCount.update(count => count + 1);
    }, SLOW_REQUEST_MS);

    return () => {
      if (done) return;
      done = true;
      clearTimeout(timer);
      if (slow) {
        this.slowCount.update(count => count - 1);
      }
    };
  }
}
