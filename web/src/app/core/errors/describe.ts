import { ApiError } from '../http/api-error';
import { Messages } from '../i18n/messages.en';

/** What to tell the user, with the correlation id when the API returned one. Never raw details. */
export function describe(error: unknown, t: Messages): string {
  if (!(error instanceof ApiError)) {
    return t.errors.unexpected;
  }

  const message = t.errors.api(error.code, error.title);
  return error.correlationId ? t.errors.withReference(message, error.correlationId) : message;
}
