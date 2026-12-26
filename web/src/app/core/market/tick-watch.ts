import { effect, Signal, untracked } from '@angular/core';
import { ConnectionStatus } from './price.model';

/** A server-side change can fail and be retried on the next tick; after this many tries stop asking. */
const MAX_CHECKS = 3;

/**
 * Decides when a tick is worth a request. The server saves what a tick changed before it publishes
 * the prices, so an item this client still shows as waiting at a price that settles it is out of date.
 */
export class TickWatch {
  private lastTick: number | null = null;
  private readonly checks = new Map<string, number>();

  /** @param due ids of the items the current prices should have settled */
  shouldAsk(due: readonly string[], tick: number | null): boolean {
    for (const id of this.checks.keys()) {
      if (!due.includes(id)) {
        this.checks.delete(id);
      }
    }

    if (tick === null || tick === this.lastTick) {
      return false; // Already asked for this tick; the reloaded items bring us back here.
    }

    const fresh = due.filter((id) => (this.checks.get(id) ?? 0) < MAX_CHECKS);
    if (fresh.length === 0) {
      return false;
    }

    this.lastTick = tick;
    fresh.forEach((id) => this.checks.set(id, (this.checks.get(id) ?? 0) + 1));
    return true;
  }
}

/** Runs `action` when the stream is live again after an interruption. Call it in an injection context. */
export function onReconnect(status: Signal<ConnectionStatus>, action: () => void): void {
  let interrupted = false;
  effect(() => {
    const current = status();
    if (current === 'live' && interrupted) {
      untracked(action);
    }

    interrupted = current === 'reconnecting' || current === 'offline';
  });
}
