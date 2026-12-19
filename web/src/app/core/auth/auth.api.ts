import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiConfiguration } from '../api/generated/api-configuration';
import { login } from '../api/generated/fn/auth/login';
import { logout } from '../api/generated/fn/auth/logout';
import { refresh } from '../api/generated/fn/auth/refresh';
import { AccessTokenResponse } from '../api/generated/models';

/** Facade over the generated auth client: the rest of the app never touches generated code. */
@Injectable({ providedIn: 'root' })
export class AuthApi {
  private readonly http = inject(HttpClient);
  private readonly config = inject(ApiConfiguration);

  login(email: string, password: string): Observable<AccessTokenResponse> {
    return login(this.http, this.config.rootUrl, { body: { email, password } }).pipe(map((r) => r.body));
  }

  refresh(): Observable<AccessTokenResponse> {
    return refresh(this.http, this.config.rootUrl).pipe(map((r) => r.body));
  }

  logout(): Observable<void> {
    return logout(this.http, this.config.rootUrl).pipe(map(() => undefined));
  }
}
