import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiConfiguration } from '../../core/api/generated/api-configuration';
import { listPortfolios } from '../../core/api/generated/fn/portfolios/list-portfolios';
import { PortfolioSummary, toPortfolioSummary } from './portfolio.adapter';

/** Facade over the generated portfolio client; returns view models, never DTOs. */
@Injectable({ providedIn: 'root' })
export class PortfolioApi {
  private readonly http = inject(HttpClient);
  private readonly config = inject(ApiConfiguration);

  list(): Observable<PortfolioSummary[]> {
    return listPortfolios(this.http, this.config.rootUrl).pipe(map((r) => r.body.map(toPortfolioSummary)));
  }
}
