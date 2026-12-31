import { effect, inject, untracked } from '@angular/core';
import { patchState, signalStore, withHooks, withMethods, withProps, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import {
  catchError,
  distinctUntilChanged,
  EMPTY,
  map,
  Observable,
  pipe,
  startWith,
  Subject,
  switchMap,
  tap,
} from 'rxjs';
import { CreateAlertRequest } from '../api/generated/models';
import { Formats } from '../i18n/formats';
import { I18n } from '../i18n/i18n';
import { PriceStore } from '../market/price.store';
import { onReconnect, TickWatch } from '../market/tick-watch';
import { ToastService } from '../ui/toast.service';
import { AlertApi } from './alert.api';
import { AlertView, dueAlerts } from './alert.model';

interface AlertState {
  /** Null until the first load. */
  alerts: readonly AlertView[] | null;
  /** The first load failed. A later failure keeps the alerts already shown. */
  failed: boolean;
}

const initial: AlertState = { alerts: null, failed: false };

/** Long enough to notice while looking elsewhere on the page. */
const TOAST_MS = 10_000;

/**
 * Store (Flux) for the user's price alerts. It lives as long as the app, so a triggered alert is
 * announced on every page. The price stream carries public prices only: the store notices that a
 * price reached an alert and asks the server, which decides.
 */
export const AlertStore = signalStore(
  { providedIn: 'root' },
  withState<AlertState>(initial),
  withProps(() => ({ _reloads: new Subject<void>(), _watch: new TickWatch() })),
  withMethods(
    (store, api = inject(AlertApi), toasts = inject(ToastService), i18n = inject(I18n), format = inject(Formats)) => {
      const describeTrigger = ({ symbol, direction, targetPrice, triggeredPrice, currency }: AlertView): string =>
        i18n
          .t()
          .alerts.toast(
            symbol,
            format.money(triggeredPrice ?? targetPrice, currency),
            direction,
            format.money(targetPrice, currency),
          );

      const received = (alerts: readonly AlertView[]): void => {
        const active = new Set((store.alerts() ?? []).filter((a) => a.triggeredAt === null).map((a) => a.id));
        patchState(store, { alerts, failed: false });
        alerts
          .filter((a) => a.triggeredAt !== null && active.has(a.id))
          .forEach((a) => toasts.show('info', describeTrigger(a), TOAST_MS));
      };

      return {
        /** Loads the alerts of the signed-in user and forgets them on sign-out. */
        follow: rxMethod<string | null>(
          pipe(
            distinctUntilChanged(),
            tap(() => patchState(store, initial)),
            switchMap((userId) => (userId === null ? EMPTY : store._reloads.pipe(startWith(undefined)))),
            // A newer request replaces an older one, so an answer from before a change is never shown.
            switchMap(() =>
              api.list().pipe(
                tap(received),
                catchError(() => {
                  patchState(store, ({ alerts }) => ({ failed: alerts === null }));
                  return EMPTY;
                }),
              ),
            ),
          ),
        ),

        reload(): void {
          store._reloads.next();
        },

        create(request: CreateAlertRequest): Observable<AlertView> {
          return api.create(request).pipe(
            tap((alert) => {
              // Known at once, so it is announced even if the next tick triggers it.
              patchState(store, ({ alerts }) => ({ alerts: [alert, ...(alerts ?? [])] }));
              store._reloads.next();
            }),
          );
        },

        remove(alertId: string): Observable<void> {
          return api.delete(alertId).pipe(
            tap(() => {
              patchState(store, ({ alerts }) => ({ alerts: alerts?.filter((a) => a.id !== alertId) ?? null }));
              store._reloads.next();
            }),
            map(() => undefined),
          );
        },
      };
    },
  ),
  withHooks({
    onInit(store, prices = inject(PriceStore)) {
      effect(() => {
        const due = dueAlerts(store.alerts() ?? [], prices.prices());
        if (store._watch.shouldAsk(due, prices.receivedAt())) {
          untracked(() => store.reload());
        }
      });
      // Alerts may have triggered while the stream was down, at a price this client never saw.
      onReconnect(prices.status, () => store.reload());
    },
  }),
);
