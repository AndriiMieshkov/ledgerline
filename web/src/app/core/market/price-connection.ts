import { Injectable } from '@angular/core';
import type { HubConnection } from '@microsoft/signalr';
import { Observable } from 'rxjs';
import { PriceTick } from './price.model';

export type ConnectionEvent = { readonly kind: 'open' } | { readonly kind: 'tick'; readonly tick: PriceTick };

/**
 * Adapter over the SignalR client: one connection as a cold observable. It errors when the
 * connection fails or closes, and unsubscribing closes it. `PriceStream` decides about retries.
 */
@Injectable({ providedIn: 'root' })
export class PriceConnection {
  open(accessToken: string): Observable<ConnectionEvent> {
    return new Observable((subscriber) => {
      let hub: HubConnection | undefined;

      const start = async (): Promise<void> => {
        // Loaded on demand, so the sign-in page does not pay for it.
        const { HttpTransportType, HubConnectionBuilder, LogLevel } = await import('@microsoft/signalr');
        if (subscriber.closed) {
          return;
        }

        hub = new HubConnectionBuilder()
          .withUrl('/hubs/prices', {
            transport: HttpTransportType.WebSockets,
            skipNegotiation: true,
            accessTokenFactory: () => accessToken,
          })
          // The client logs its URL, and the URL carries the access token.
          .configureLogging(LogLevel.None)
          .build();
        hub.on('PricesChanged', (tick: PriceTick) => subscriber.next({ kind: 'tick', tick }));
        hub.onclose((error) => subscriber.error(error ?? new Error('The price stream closed.')));
        await hub.start();
        subscriber.next({ kind: 'open' });
      };

      start().catch((error: unknown) => subscriber.error(error));
      return () => void hub?.stop();
    });
  }
}
