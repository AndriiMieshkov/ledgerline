import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import {
  catchError,
  concat,
  defer,
  EMPTY,
  fromEvent,
  ignoreElements,
  map,
  Observable,
  of,
  race,
  repeat,
  switchMap,
  take,
  tap,
  timeout,
  timer,
} from 'rxjs';
import { SessionRefresher } from '../auth/session-refresher';
import { SessionStore } from '../auth/session.store';
import { PriceConnection } from './price-connection';
import { ConnectionStatus, PriceTick } from './price.model';

export type PriceStreamEvent =
  { readonly kind: 'status'; readonly status: ConnectionStatus } | { readonly kind: 'tick'; readonly tick: PriceTick };

const FIRST_DELAY_MS = 1_000;
const MAX_DELAY_MS = 30_000;
/** One attempt, token included. A proxy in front of a dead server can hang instead of refusing. */
const CONNECT_TIMEOUT_MS = 10_000;
/** A token this close to expiry is replaced before connecting. */
const TOKEN_MARGIN_MS = 30_000;
/** Down for this long, the user is told the prices are offline. Retries go on. */
const OFFLINE_AFTER_MS = 10_000;

/**
 * Exponential backoff with jitter: the ceiling doubles from 1 s to 30 s, and the delay is random
 * in its upper half, so clients dropped by one server restart do not all return at once.
 */
export function backoffDelay(failures: number, random: () => number = Math.random): number {
  const ceiling = Math.min(MAX_DELAY_MS, FIRST_DELAY_MS * 2 ** failures);
  return ceiling / 2 + (random() * ceiling) / 2;
}

/** Prices for as long as someone is subscribed: connects, and reconnects whenever that ends. */
@Injectable({ providedIn: 'root' })
export class PriceStream {
  private readonly connection = inject(PriceConnection);
  private readonly session = inject(SessionStore);
  private readonly refresher = inject(SessionRefresher);
  private readonly router = inject(Router);

  events(): Observable<PriceStreamEvent> {
    return defer(() => {
      let failures = 0;
      let downSince: number | null = null;

      const connected = defer(() => this.freshToken()).pipe(
        switchMap((token) => this.connection.open(token)),
        timeout({ first: CONNECT_TIMEOUT_MS }),
        map((event): PriceStreamEvent => (event.kind === 'open' ? status('live') : event)),
        // Only a price proves the stream works. Resetting on "open" would let a server that
        // accepts and then drops connections be hammered at the shortest delay.
        tap((event) => {
          if (event.kind === 'tick') {
            failures = 0;
            downSince = null;
          }
        }),
        catchError(() => EMPTY),
      );

      const pause = defer(() => {
        const delay = backoffDelay(failures++);
        downSince ??= Date.now();
        const offline = Date.now() - downSince >= OFFLINE_AFTER_MS || !navigator.onLine;
        return concat(
          of(status(offline ? 'offline' : 'reconnecting')),
          // No need to sit out a long delay once the network is back.
          race(timer(delay), fromEvent(window, 'online')).pipe(take(1), ignoreElements()),
        );
      });

      return concat(of(status('connecting')), concat(connected, pause).pipe(repeat()));
    });
  }

  private freshToken(): Observable<string> {
    const token = this.session.accessToken();
    const expiresAt = this.session.expiresAt();
    if (token !== null && expiresAt !== null && expiresAt - Date.now() > TOKEN_MARGIN_MS) {
      return of(token);
    }

    return this.refresher.refresh().pipe(
      switchMap((refreshed) => {
        const renewed = this.session.accessToken();
        if (refreshed && renewed !== null) {
          return of(renewed);
        }

        // The session is over. Clearing it also ends this stream (see PriceStore).
        void this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
        return EMPTY;
      }),
    );
  }
}

function status(value: ConnectionStatus): PriceStreamEvent {
  return { kind: 'status', status: value };
}
