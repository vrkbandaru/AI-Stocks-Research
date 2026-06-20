import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ResearchService } from '../../core/services/research.service';
import { StockReport } from '../../core/models/models';

@Component({
  selector: 'app-history',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <div class="history-page">
      <div class="page-title-row">
        <h1 class="page-title">Analysis History</h1>
        <a routerLink="/research" class="btn-new">+ New Analysis</a>
      </div>

      <div *ngIf="loading" class="loading-msg">Loading history…</div>

      <div class="history-list" *ngIf="!loading">
        <div class="hist-item" *ngFor="let r of reports" [routerLink]="['/research', r.ticker]">
          <div class="hi-ticker">{{ r.ticker }}</div>
          <div class="hi-name">{{ r.stockName }}</div>
          <span class="badge" [class]="badgeClass(r.recommendation)">{{ r.recommendation }}</span>
          <div class="hi-conf">{{ r.confidencePercent | number:'1.0-0' }}%</div>
          <div class="hi-upside">{{ r.upsideMin >= 0 ? '+' : '' }}{{ r.upsideMin }}% / {{ r.upsideMax >= 0 ? '+' : '' }}{{ r.upsideMax }}%</div>
          <div class="hi-date">{{ r.generatedAt | date:'mediumDate' }}</div>
          <div class="hi-arrow">→</div>
        </div>
        <div class="empty" *ngIf="!reports.length">
          No analysis history yet. <a routerLink="/research">Run your first analysis →</a>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .history-page { padding: 24px; }
    .page-title-row { display: flex; align-items: center; justify-content: space-between; margin-bottom: 20px; }
    .page-title { font-size: 20px; font-weight: 700; color: var(--text-primary); }
    .btn-new { padding: 8px 18px; background: #1D4ED8; color: #fff; border-radius: 8px; font-size: 13px; font-weight: 500; text-decoration: none; }
    .loading-msg { color: var(--text-secondary); font-size: 14px; padding: 24px 0; }

    .history-list { display: flex; flex-direction: column; gap: 6px; }
    .hist-item {
      display: grid;
      grid-template-columns: 80px 1fr auto auto auto auto 24px;
      gap: 12px; align-items: center;
      background: var(--bg-primary); border: 0.5px solid var(--border);
      border-radius: 10px; padding: 13px 16px;
      cursor: pointer; transition: all 0.12s; text-decoration: none;
    }
    .hist-item:hover { border-color: #1D4ED8; box-shadow: 0 2px 8px rgba(29,78,216,0.08); }
    .hi-ticker { font-size: 14px; font-weight: 700; color: var(--text-primary); }
    .hi-name { font-size: 12px; color: var(--text-secondary); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .hi-conf { font-size: 13px; color: var(--text-secondary); }
    .hi-upside { font-size: 12px; color: var(--text-secondary); }
    .hi-date { font-size: 12px; color: var(--text-tertiary); white-space: nowrap; }
    .hi-arrow { color: var(--text-tertiary); font-size: 14px; }
    .badge { font-size: 10px; padding: 3px 9px; border-radius: 10px; font-weight: 600; }
    .badge-buy { background: #EAF3DE; color: #2E5C0E; }
    .badge-hold { background: #FEF3C7; color: #854F0B; }
    .badge-sell { background: #FEE2E2; color: #991B1B; }
    .empty { font-size: 13px; color: var(--text-secondary); padding: 32px 0; text-align: center; }
    .empty a { color: #1D4ED8; }
  `]
})
export class HistoryComponent implements OnInit {
  reports: StockReport[] = [];
  loading = true;

  constructor(private researchService: ResearchService) {}

  ngOnInit(): void {
    this.researchService.getAllReports(1, 100).subscribe({
      next: r => { this.reports = r; this.loading = false; },
      error: () => { this.loading = false; }
    });
  }

  badgeClass(rec: string): string { return 'badge badge-' + (rec || '').toLowerCase(); }
}
