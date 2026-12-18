# ADR-003: Access token in memory, refresh token in an HttpOnly cookie

- Status: Accepted
- Date: 2026-12-18

## Context

The Angular app calls the API on behalf of a signed-in user. Tokens must survive a page reload,
must not be readable by injected script (XSS), and must not be usable by another site (CSRF).

| Option | XSS can steal it | Sent by the browser on cross-site requests |
|---|---|---|
| Token in `localStorage` / `sessionStorage` | yes | no |
| Token in a cookie, used for every API call | no (HttpOnly) | yes, so every endpoint needs CSRF protection |
| Access token in memory, refresh token in an HttpOnly cookie | the short-lived access token only | only to `/api/v1/auth` |

## Decision

- **Access token:** a JWT valid for 10 minutes, returned in the login and refresh response body
  and kept in memory by the app (never in web storage). It is sent as `Authorization: Bearer`,
  which browsers never attach automatically, so ordinary API calls need no CSRF defence.
- **Refresh token:** 256 random bits in a cookie named `ledgerline_refresh` with `HttpOnly`,
  `Secure`, `SameSite=Strict` and `Path=/api/v1/auth`. Script cannot read it; the browser sends it
  only to the auth endpoints. After a reload the app calls `/api/v1/auth/refresh` to get a new
  access token.
- **Rotation:** every refresh consumes the token and issues a new one in the same family. Only a
  SHA-256 hash is stored. A consumed token presented again after a 30 second grace window means it
  was copied, so the whole family is revoked and the user must sign in again. The grace window
  covers two tabs refreshing at the same moment; the app also makes refresh single-flight.
- **CSRF on refresh and logout:** these endpoints act on a cookie, so they need protection.
  `SameSite=Strict` keeps the cookie off cross-site requests, and the endpoints also require a
  custom `X-Ledgerline-Csrf` header, which a cross-site form cannot send and a cross-origin script
  can only send after a CORS preflight that the allowlist refuses.

## Consequences

- A successful XSS can still act as the user while the page is open, but cannot carry a
  long-lived credential away; a strict CSP (`script-src 'self'`) makes XSS harder in the first place.
- The app and the API should share a site. In Compose, nginx serves the app and proxies `/api`,
  so they share one origin; the Angular dev server is allowed through CORS with credentials.
- Signing keys are symmetric (HMAC-SHA256) and come from configuration, each with a key id.
  Rotation: add the new key, make it active, remove the old key after the access-token lifetime.
  If another service ever needs to validate tokens, switch to an asymmetric key (ES256) and
  publish the public keys.
