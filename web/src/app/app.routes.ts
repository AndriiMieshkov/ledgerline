import { Routes } from '@angular/router';
import { roleGuard, signedInGuard, signedOutGuard } from './core/auth/auth.guards';
import { page } from './core/i18n/page-title';

/** Every feature is lazy-loaded; guards read roles from route data. */
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'portfolios' },
  {
    path: 'login',
    canMatch: [signedOutGuard],
    title: page('signIn'),
    loadComponent: () => import('./features/auth/login.page').then((m) => m.LoginPage),
  },
  {
    path: 'portfolios',
    canMatch: [signedInGuard],
    title: page('portfolios'),
    loadComponent: () => import('./features/portfolios/portfolios.page').then((m) => m.PortfoliosPage),
  },
  {
    path: 'portfolios/:portfolioId',
    canMatch: [signedInGuard],
    title: page('portfolio'),
    loadComponent: () => import('./features/trading/portfolio-detail.page').then((m) => m.PortfolioDetailPage),
  },
  {
    path: 'trade',
    canMatch: [signedInGuard, roleGuard],
    data: { roles: ['trader'] },
    title: page('trade'),
    loadComponent: () => import('./features/trade/trade.page').then((m) => m.TradePage),
  },
  {
    path: 'alerts',
    canMatch: [signedInGuard],
    title: page('alerts'),
    loadComponent: () => import('./features/alerts/alerts.page').then((m) => m.AlertsPage),
  },
  {
    path: 'forbidden',
    title: page('forbidden'),
    loadComponent: () => import('./features/errors/error-pages').then((m) => m.ForbiddenPage),
  },
  {
    path: '**',
    title: page('notFound'),
    loadComponent: () => import('./features/errors/error-pages').then((m) => m.NotFoundPage),
  },
];
