import { AccessTokenResponse } from '../api/generated/models';

export function tokenResponse(accessToken: string, roles: string[] = ['trader']): AccessTokenResponse {
  return {
    accessToken,
    tokenType: 'Bearer',
    expiresIn: 600,
    expiresAt: new Date(Date.now() + 600_000).toISOString(),
    user: { id: 'user-1', email: 'trader@demo.ledgerline.dev', roles },
  };
}

export const unauthorized = { status: 401, statusText: 'Unauthorized' };
