import { computed } from '@angular/core';
import { patchState, signalStore, withComputed, withMethods, withState } from '@ngrx/signals';
import { AccessTokenResponse, AuthenticatedUser } from '../api/generated/models';

export type Role = 'viewer' | 'trader' | 'admin';

interface SessionState {
  user: AuthenticatedUser | null;
  /** Held in memory only, never in localStorage or sessionStorage (see ADR-003). */
  accessToken: string | null;
  /** Epoch milliseconds on this device's clock, which may disagree with the server's. */
  expiresAt: number | null;
}

const signedOut: SessionState = { user: null, accessToken: null, expiresAt: null };

/** Store (Flux): the single source of truth for who is signed in. */
export const SessionStore = signalStore(
  { providedIn: 'root' },
  withState<SessionState>(signedOut),
  withComputed(({ user }) => ({
    isSignedIn: computed(() => user() !== null),
    roles: computed(() => (user()?.roles ?? []) as readonly string[]),
  })),
  withMethods((store) => ({
    signIn(session: AccessTokenResponse): void {
      patchState(store, {
        user: session.user,
        accessToken: session.accessToken,
        expiresAt: Date.now() + session.expiresIn * 1000,
      });
    },
    clear(): void {
      patchState(store, signedOut);
    },
    hasAnyRole(roles: readonly string[]): boolean {
      return roles.some((role) => store.roles().includes(role));
    },
  })),
);
