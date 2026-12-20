import { ApiError } from '../../core/http/api-error';

/**
 * One key per order intent. The key is created when the ticket opens and is reused while the
 * outcome of an attempt is unknown (no response, or a server error that rolled back), so a retry
 * can never place the order twice. Once the server has answered (success, or a rule or validation
 * failure that it now replays for this key) the next submission is a new intent with a new key.
 */
export class IdempotencyKey {
  private value: string;

  constructor(private readonly generate: () => string = () => crypto.randomUUID()) {
    this.value = generate();
  }

  get current(): string {
    return this.value;
  }

  /** Call after every attempt with the error, or nothing on success. */
  settle(error?: unknown): void {
    if (!IdempotencyKey.isUncertain(error)) {
      this.value = this.generate();
    }
  }

  static isUncertain(error: unknown): boolean {
    if (!(error instanceof ApiError)) {
      return error !== undefined;
    }

    return error.status === 0 || error.status >= 500 || error.code === 'idempotency.in_progress';
  }
}
