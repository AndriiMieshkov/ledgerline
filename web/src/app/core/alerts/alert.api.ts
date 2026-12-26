import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiConfiguration } from '../api/generated/api-configuration';
import { createAlert } from '../api/generated/fn/alerts/create-alert';
import { deleteAlert } from '../api/generated/fn/alerts/delete-alert';
import { listAlerts } from '../api/generated/fn/alerts/list-alerts';
import { CreateAlertRequest } from '../api/generated/models';
import { AlertView, toAlertView } from './alert.model';

/** Facade over the generated alerts client; returns view models, never DTOs. */
@Injectable({ providedIn: 'root' })
export class AlertApi {
  private readonly http = inject(HttpClient);
  private readonly config = inject(ApiConfiguration);

  list(): Observable<AlertView[]> {
    return listAlerts(this.http, this.config.rootUrl).pipe(map((r) => r.body.map(toAlertView)));
  }

  create(request: CreateAlertRequest): Observable<AlertView> {
    return createAlert(this.http, this.config.rootUrl, { body: request }).pipe(map((r) => toAlertView(r.body)));
  }

  delete(alertId: string): Observable<void> {
    return deleteAlert(this.http, this.config.rootUrl, { alertId }).pipe(map(() => undefined));
  }
}
