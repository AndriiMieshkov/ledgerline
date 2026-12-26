import { Routes } from '@angular/router';
import { roleGuard, signedInGuard, signedOutGuard } from './core/auth/auth.guards';

/** Every feature is lazy-loaded; guards read roles from route data. */
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'portfolios' },
  {
    path: 'login',
    canMatch: [signedOutGuard],
    title: 'Sign in · Ledgerline',
    loadComponent: () => import('./features/auth/login.page').then((m) => m.LoginPage),
  },
  {
    path: 'portfolios',
    canMatch: [signedInGuard],
    title: 'Portfolios · Ledgerline',
    loadComponent: () => import('./features/portfolios/portfolios.page').then((m) => m.PortfoliosPage),
  },
  {
    path: 'portfolios/:portfolioId',
    canMatch: [signedInGuard],
    title: 'Portfolio · Ledgerline',
    loadComponent: () => import('./features/trading/portfolio-detail.page').then((m) => m.PortfolioDetailPage),
  },
  {
    path: 'trade',
    canMatch: [signedInGuard, roleGuard],
    data: { roles: ['trader'] },
    title: 'Trade · Ledgerline',
    loadComponent: () => import('./features/trade/trade.page').then((m) => m.TradePage),
  },
  {
    path: 'alerts',
    canMatch: [signedInGuard],
    title: 'Price alerts · Ledgerline',
    loadComponent: () => import('./features/alerts/alerts.page').then((m) => m.AlertsPage),
  },
  {
    path: 'forbidden',
    title: 'Not available · Ledgerline',
    loadComponent: () => import('./features/errors/error-pages').then((m) => m.ForbiddenPage),
  },
  {
    path: '**',
    title: 'Not found · Ledgerline',
    loadComponent: () => import('./features/errors/error-pages').then((m) => m.NotFoundPage),
  },
];
