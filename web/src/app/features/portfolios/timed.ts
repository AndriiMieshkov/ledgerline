import { WritableSignal } from '@angular/core';
import { defer, Observable, tap } from 'rxjs';

/** Records when the request behind a value was sent, once the value is here. */
export function timed<T>(source: Observable<T>, requestedAt: WritableSignal<number>): Observable<T> {
  return defer(() => {
    const sentAt = Date.now();
    return source.pipe(tap(() => requestedAt.set(sentAt)));
  });
}
