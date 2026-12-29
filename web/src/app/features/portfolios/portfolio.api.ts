import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiConfiguration } from '../../core/api/generated/api-configuration';
import { listInstruments } from '../../core/api/generated/fn/instruments/list-instruments';
import { cancelOrder } from '../../core/api/generated/fn/orders/cancel-order';
import { placeOrder } from '../../core/api/generated/fn/orders/place-order';
import { getPortfolio } from '../../core/api/generated/fn/portfolios/get-portfolio';
import { getValueHistory } from '../../core/api/generated/fn/portfolios/get-value-history';
import { listOrders } from '../../core/api/generated/fn/portfolios/list-orders';
import { listPortfolios } from '../../core/api/generated/fn/portfolios/list-portfolios';
import { PlaceOrderRequest, ValueRange } from '../../core/api/generated/models';
import { ValueHistory } from './charts/value-series';
import {
  InstrumentView,
  OrderView,
  PortfolioDetail,
  PortfolioSummary,
  toInstrumentView,
  toOrderView,
  toPortfolioDetail,
  toPortfolioSummary,
  toValueHistory,
} from './portfolio.adapter';

export type OrderRequest = PlaceOrderRequest;

/** How many recent orders the history shows. */
export const ORDER_HISTORY_SIZE = 50;

/** Facade over the generated portfolio, order and instrument clients; returns view models, never DTOs. */
@Injectable({ providedIn: 'root' })
export class PortfolioApi {
  private readonly http = inject(HttpClient);
  private readonly config = inject(ApiConfiguration);

  list(): Observable<PortfolioSummary[]> {
    return listPortfolios(this.http, this.config.rootUrl).pipe(map((r) => r.body.map(toPortfolioSummary)));
  }

  get(portfolioId: string): Observable<PortfolioDetail> {
    return getPortfolio(this.http, this.config.rootUrl, { portfolioId }).pipe(map((r) => toPortfolioDetail(r.body)));
  }

  valueHistory(portfolioId: string, range: ValueRange): Observable<ValueHistory> {
    return getValueHistory(this.http, this.config.rootUrl, { portfolioId, range }).pipe(
      map((r) => toValueHistory(r.body)),
    );
  }

  orders(portfolioId: string): Observable<OrderView[]> {
    return listOrders(this.http, this.config.rootUrl, { portfolioId, pageSize: ORDER_HISTORY_SIZE }).pipe(
      map((r) => r.body.items.map(toOrderView)),
    );
  }

  instruments(): Observable<InstrumentView[]> {
    return listInstruments(this.http, this.config.rootUrl).pipe(map((r) => r.body.map(toInstrumentView)));
  }

  /** The same key must be sent again on a retry so the server can return the first result. */
  placeOrder(request: OrderRequest, idempotencyKey: string): Observable<OrderView> {
    return placeOrder(this.http, this.config.rootUrl, { 'Idempotency-Key': idempotencyKey, body: request }).pipe(
      map((r) => toOrderView(r.body)),
    );
  }

  cancelOrder(order: Pick<OrderView, 'id' | 'version'>): Observable<OrderView> {
    return cancelOrder(this.http, this.config.rootUrl, { orderId: order.id, body: { version: order.version } }).pipe(
      map((r) => toOrderView(r.body)),
    );
  }
}
