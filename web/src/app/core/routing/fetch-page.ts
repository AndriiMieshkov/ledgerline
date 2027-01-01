import { Route, Routes } from '@angular/router';

/**
 * Starts loading the code of the page at `path` before the router asks for it. The router waits for
 * the session, as its guards need the roles; the download does not have to. The guards still decide
 * what is shown, and the code of a page is public anyway.
 */
export function fetchPage(routes: Routes, path: string): void {
  const segments = path.split('/').filter(Boolean);
  const page = routes.find((route) => matches(route, segments));
  // A failed download is reported when the router tries again.
  Promise.resolve(page?.loadComponent?.()).catch(() => undefined);
}

function matches(route: Route, segments: readonly string[]): boolean {
  const parts = route.path?.split('/') ?? [];
  return (
    parts.length === segments.length && parts.every((part, index) => part.startsWith(':') || part === segments[index])
  );
}
