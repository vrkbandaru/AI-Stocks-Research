import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', redirectTo: 'research', pathMatch: 'full' },
  {
    path: 'research',
    loadComponent: () => import('./features/research/pages/research-page.component')
      .then(m => m.ResearchPageComponent)
  },
  {
    path: 'research/:ticker',
    loadComponent: () => import('./features/research/pages/report-page.component')
      .then(m => m.ReportPageComponent)
  },
  {
    path: 'portfolio',
    loadComponent: () => import('./features/portfolio/portfolio.component')
      .then(m => m.PortfolioComponent)
  },
  {
    path: 'history',
    loadComponent: () => import('./features/history/history.component')
      .then(m => m.HistoryComponent)
  },
  {
    path: 'diagnostics',
    loadComponent: () => import('./features/diagnostics/diagnostics.component')
      .then(m => m.DiagnosticsComponent)
  },
  {
    path: 'breakouts',
    loadComponent: () => import('./features/breakouts/breakouts.component')
      .then(m => m.BreakoutsComponent)
  },
  {
    path: 'track-record',
    loadComponent: () => import('./features/calibration/calibration.component')
      .then(m => m.CalibrationComponent)
  },
  { path: '**', redirectTo: 'research' }
];
