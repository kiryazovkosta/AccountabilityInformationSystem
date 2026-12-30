import { HttpErrorResponse } from '@angular/common/http';
import { Endpoints } from './endpoints-config';

const NOT_READY_STATUSES = new Set([0, 500, 502, 503, 504]);

/** The server gave no usable answer (no connection, starting, database asleep). Says nothing about the session. */
export function isServerNotReady(error: unknown): error is HttpErrorResponse {
  return error instanceof HttpErrorResponse && NOT_READY_STATUSES.has(error.status);
}

/**
 * A refresh token works only once, so the refresh is repeated only after a 503, which says that the
 * database was not reached. After any other failure the token may already be used.
 */
export function canRetryAutomatically(error: unknown): boolean {
  if (!isServerNotReady(error)) {
    return false;
  }
  return error.status === 503 || !error.url?.includes(Endpoints.refresh);
}
