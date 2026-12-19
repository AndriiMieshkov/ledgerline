/**
 * Every failed API call surfaces as an ApiError, mapped from RFC 9457 problem details. Components
 * branch on `code` (stable) and show `title` (client-safe), never raw HTTP errors.
 */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly code: string,
    readonly title: string,
    readonly fieldErrors: Readonly<Record<string, readonly string[]>> = {},
    readonly correlationId?: string,
  ) {
    super(title);
    this.name = 'ApiError';
  }

  static network(): ApiError {
    return new ApiError(0, 'network.unavailable', 'Cannot reach the server. Check your connection.');
  }
}

interface ProblemBody {
  title?: unknown;
  code?: unknown;
  errors?: unknown;
  correlationId?: unknown;
}

export function toApiError(status: number, body: unknown): ApiError {
  if (status === 0) {
    return ApiError.network();
  }

  const problem: ProblemBody = typeof body === 'object' && body !== null ? body : {};
  const title = typeof problem.title === 'string' ? problem.title : 'The request failed.';
  const code = typeof problem.code === 'string' ? problem.code : `http.${status}`;
  const correlationId = typeof problem.correlationId === 'string' ? problem.correlationId : undefined;
  return new ApiError(status, code, title, fieldErrors(problem.errors), correlationId);
}

function fieldErrors(errors: unknown): Record<string, string[]> {
  if (typeof errors !== 'object' || errors === null) {
    return {};
  }

  return Object.fromEntries(
    Object.entries(errors).map(([field, messages]) => [
      field,
      Array.isArray(messages) ? messages.filter((m): m is string => typeof m === 'string') : [],
    ]),
  );
}
