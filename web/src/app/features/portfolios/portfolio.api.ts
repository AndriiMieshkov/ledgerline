import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiConfiguration } from '../../core/api/generated/api-configuration';
import { listInstruments } from '../../core/api/generated/fn/instruments/list-instruments';
import { getOrder } from '../../core/api/generated/fn/orders/get-order';
import { cancelOrder } from '../../core/api/generated/fn/orders/cancel-order';
import { placeOrder } from '../../core/api/generated/fn/orders/place-order';
import { getPortfolio } from '../../core/api/generated/fn/portfolios/get-portfolio';
import { getValueHistory } from '../../core/api/generated/fn/portfolios/get-value-history';
import { listOrders } from '../../core/api/generated/fn/portfolios/list-orders';
import { listPortfolios } from '../../core/api/generated/fn/portfolios/list-portfolios';
import { OrderStatus, PlaceOrderRequest, ValueRange } from '../../core/api/generated/models';
import { ValueHistory } from './charts/value-series';
import {
  InstrumentView,
  OrderView,
  OrderFilter,
  OrderPage,
  PortfolioDetail,
  toInstrumentView,
  toOrderPage,
  toOrderView,
  toPortfolioDetail,
  toValueHistory,
} from './portfolio.adapter';

export type OrderRequest = PlaceOrderRequest;

export const ORDER_PAGE_SIZE = 10;

/** The server's largest page. */
const MAX_PAGE_SIZE = 100;

const FILTER_STATUS: Readonly<Record<OrderFilter, OrderStatus | undefined>> = {
  All: undefined,
  Open: 'Accepted',
  Filled: 'Filled',
  Cancelled: 'Cancelled',
};

/** Facade over the generated portfolio, order and instrument clients; returns view models, never DTOs. */
@Injectable({ providedIn: 'root' })
export class PortfolioApi {
  private readonly http = inject(HttpClient);
  private readonly config = inject(ApiConfiguration);

  list(): Observable<PortfolioDetail[]> {
    return listPortfolios(this.http, this.config.rootUrl).pipe(map((r) => r.body.map(toPortfolioDetail)));
  }

  get(portfolioId: string): Observable<PortfolioDetail> {
    return getPortfolio(this.http, this.config.rootUrl, { portfolioId }).pipe(map((r) => toPortfolioDetail(r.body)));
  }

  valueHistory(portfolioId: string, range: ValueRange): Observable<ValueHistory> {
    return getValueHistory(this.http, this.config.rootUrl, { portfolioId, range }).pipe(
      map((r) => toValueHistory(r.body)),
    );
  }

  /** One page of the order history, newest first. */
  orders(portfolioId: string, filter: OrderFilter, page: number): Observable<OrderPage> {
    const status = FILTER_STATUS[filter];
    return listOrders(this.http, this.config.rootUrl, { portfolioId, status, page, pageSize: ORDER_PAGE_SIZE }).pipe(
      map((r) => toOrderPage(r.body)),
    );
  }

  /** The orders a price can still fill, whatever page of the history is on screen. */
  openOrders(portfolioId: string): Observable<OrderPage> {
    const status = FILTER_STATUS.Open;
    return listOrders(this.http, this.config.rootUrl, { portfolioId, status, pageSize: MAX_PAGE_SIZE }).pipe(
      map((r) => toOrderPage(r.body)),
    );
  }

  order(orderId: string): Observable<OrderView> {
    return getOrder(this.http, this.config.rootUrl, { orderId }).pipe(map((r) => toOrderView(r.body)));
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
