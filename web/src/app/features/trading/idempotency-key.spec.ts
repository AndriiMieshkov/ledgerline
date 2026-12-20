import { ApiError } from '../../core/http/api-error';
import { IdempotencyKey } from './idempotency-key';

describe('IdempotencyKey', () => {
  let counter: number;
  let key: IdempotencyKey;

  beforeEach(() => {
    counter = 0;
    key = new IdempotencyKey(() => `key-${++counter}`);
  });

  it('is created up front', () => {
    expect(key.current).toBe('key-1');
  });

  it.each([
    ['no response', ApiError.network()],
    ['a server error', new ApiError(500, 'http.500', 'Unexpected error.')],
    ['a request still in progress', new ApiError(409, 'idempotency.in_progress', 'Still processing.')],
  ])('is kept after %s, so a retry cannot place the order twice', (_, error) => {
    key.settle(error);
    expect(key.current).toBe('key-1');
  });

  it.each([
    ['success', undefined],
    ['a rule failure', new ApiError(422, 'portfolio.insufficient_cash', 'Not enough cash.')],
    ['a validation failure', new ApiError(400, 'validation_failed', 'Invalid.')],
  ])('changes after %s, because the server has answered for that key', (_, error) => {
    key.settle(error);
    expect(key.current).toBe('key-2');
  });
});
