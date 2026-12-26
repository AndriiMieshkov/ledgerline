import { inject } from '@angular/core';
import { patchState, signalStore, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { distinctUntilChanged, EMPTY, pipe, switchMap, tap } from 'rxjs';
import { MoneyDto } from '../api/generated/models';
import { PriceStream } from './price-stream';
import { ConnectionStatus } from './price.model';

interface PriceState {
  status: ConnectionStatus;
  /** Latest streamed price by symbol; empty until the first tick. */
  prices: Readonly<Record<string, MoneyDto>>;
  /** When the last tick arrived, on this device's clock. */
  receivedAt: number | null;
}

const initial: PriceState = { status: 'idle', prices: {}, receivedAt: null };

/** Store (Flux) for live prices, fed by the one stream the whole app shares. */
export const PriceStore = signalStore(
  { providedIn: 'root' },
  withState<PriceState>(initial),
  withMethods((store, stream = inject(PriceStream)) => ({
    /** Streams while there is a user. Keyed on the user, so a token refresh does not reconnect. */
    follow: rxMethod<string | null>(
      pipe(
        distinctUntilChanged(),
        tap(() => patchState(store, initial)),
        switchMap((userId) => (userId === null ? EMPTY : stream.events())),
        tap((event) => {
          if (event.kind === 'status') {
            patchState(store, { status: event.status });
          } else {
            const latest = Object.fromEntries(event.tick.prices.map(({ symbol, price }) => [symbol, price]));
            patchState(store, ({ prices }) => ({
              prices: { ...prices, ...latest },
              receivedAt: Date.now(),
            }));
          }
        }),
      ),
    ),
  })),
);
