import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { ResearchService } from '../../core/services/research.service';
import { StockReport } from '../../core/models/models';

@Component({
  selector: 'app-portfolio',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <div class="portfolio-page">
      <div class="page-title-row">
        <div>
          <h1 class="page-title">Portfolio View</h1>
          <p class="page-sub">Based on latest agent recommendations · Live NSE/BSE data</p>
        </div>
        <a routerLink="/research" class="btn-new">+ New Analysis</a>
      </div>

      <div *ngIf="loading" class="loading-msg">Loading portfolio data…</div>

      <div *ngIf="!loading && reports.length === 0" class="empty-state">
        <div class="empty-icon">📊</div>
        <div class="empty-msg">No analysis reports yet.</div>
        <a routerLink="/research" class="btn-analyze">Start your first analysis →</a>
      </div>

      <div *ngIf="!loading && reports.length > 0">
        <!-- Summary cards -->
        <div class="summary-grid">
          <div class="sum-card">
            <div class="sum-label">Buy signals</div>
            <div class="sum-val green">{{ counts.buy }}</div>
          </div>
          <div class="sum-card">
            <div class="sum-label">Hold signals</div>
            <div class="sum-val amber">{{ counts.hold }}</div>
          </div>
          <div class="sum-card">
            <div class="sum-label">Sell signals</div>
            <div class="sum-val red">{{ counts.sell }}</div>
          </div>
          <div class="sum-card">
            <div class="sum-label">Avg Buy allocation</div>
            <div class="sum-val blue">{{ avgAllocation | number:'1.1-1' }}%</div>
          </div>
        </div>

        <!-- Allocation bar chart -->
        <div class="section-card" *ngIf="buyReports.length">
          <div class="sc-title">Allocation Overview — Buy Positions</div>
          <div class="alloc-bars">
            <div class="ab-row" *ngFor="let r of buyReports">
              <div class="ab-ticker" (click)="goReport(r.ticker)">{{ r.ticker }}</div>
              <div class="ab-name">{{ r.stockName }}</div>
              <div class="ab-track">
                <div class="ab-fill"
                  [style.width.%]="r.allocationPercent * 10"
                  [style.background]="recColor(r.recommendation)">
                </div>
              </div>
              <div class="ab-pct">{{ r.allocationPercent | number:'1.0-1' }}%</div>
              <span class="badge" [class]="badgeClass(r.recommendation)">{{ r.recommendation }}</span>
            </div>
          </div>
        </div>

        <!-- Full recommendations table -->
        <div class="section-card">
          <div class="sc-title">All Analysed Stocks</div>
          <div class="table-wrap">
            <table class="rpt-table">
              <thead>
                <tr>
                  <th>Ticker</th>
                  <th>Recommendation</th>
                  <th>Confidence</th>
                  <th>1Y Potential</th>
                  <th>Risk</th>
                  <th>Allocation</th>
                  <th>Price</th>
                  <th>Analysed</th>
                </tr>
              </thead>
              <tbody>
                <tr *ngFor="let r of reports" class="rpt-row" (click)="goReport(r.ticker)">
                  <td>
                    <div class="rt-ticker">{{ r.ticker }}</div>
                    <div class="rt-name">{{ r.stockName }}</div>
                  </td>
                  <td><span class="badge" [class]="badgeClass(r.recommendation)">{{ r.recommendation }}</span></td>
                  <td>{{ r.confidencePercent | number:'1.0-0' }}%</td>
                  <td class="upside">{{ formatUpside(r.upsideMin, r.upsideMax) }}</td>
                  <td [style.color]="riskColor(r.riskScore)">{{ r.riskScore | number:'1.1-1' }}/10</td>
                  <td>{{ r.allocationPercent | number:'1.0-1' }}%</td>
                  <td>₹{{ r.price | number:'1.0-2' }}</td>
                  <td class="rpt-date">{{ r.generatedAt | date:'dd-MMM HH:mm' }}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .portfolio-page { padding:24px; }
    .page-title-row { display:flex; align-items:flex-start; justify-content:space-between; margin-bottom:20px; }
    .page-title { font-size:20px; font-weight:700; color:var(--text-primary); margin:0 0 4px; }
    .page-sub { font-size:13px; color:var(--text-secondary); margin:0; }
    .btn-new { padding:8px 18px; background:#1D4ED8; color:#fff; border-radius:8px; font-size:13px; font-weight:500; text-decoration:none; flex-shrink:0; }
    .loading-msg { color:var(--text-secondary); font-size:14px; padding:32px 0; }
    .empty-state { display:flex; flex-direction:column; align-items:center; gap:12px; padding:60px 20px; text-align:center; }
    .empty-icon { font-size:40px; }
    .empty-msg { font-size:15px; color:var(--text-secondary); }
    .btn-analyze { padding:10px 20px; background:#1D4ED8; color:#fff; border-radius:8px; font-size:14px; text-decoration:none; }
    .summary-grid { display:grid; grid-template-columns:repeat(4,1fr); gap:10px; margin-bottom:20px; }
    .sum-card { background:var(--bg-primary); border:0.5px solid var(--border); border-radius:12px; padding:16px; }
    .sum-label { font-size:11px; color:var(--text-tertiary); text-transform:uppercase; letter-spacing:.06em; margin-bottom:6px; }
    .sum-val { font-size:28px; font-weight:700; }
    .green{color:#16a34a} .amber{color:#ca8a04} .red{color:#dc2626} .blue{color:#1D4ED8}
    .section-card { background:var(--bg-primary); border:0.5px solid var(--border); border-radius:12px; padding:18px; margin-bottom:16px; }
    .sc-title { font-size:14px; font-weight:600; color:var(--text-primary); margin-bottom:16px; }
    .alloc-bars { display:flex; flex-direction:column; gap:10px; }
    .ab-row { display:flex; align-items:center; gap:10px; }
    .ab-ticker { font-size:13px; font-weight:700; color:#1D4ED8; min-width:60px; cursor:pointer; }
    .ab-ticker:hover { text-decoration:underline; }
    .ab-name { font-size:12px; color:var(--text-secondary); min-width:160px; white-space:nowrap; overflow:hidden; text-overflow:ellipsis; }
    .ab-track { flex:1; height:8px; background:var(--bg-secondary); border-radius:4px; overflow:hidden; }
    .ab-fill { height:100%; border-radius:4px; transition:width .4s; }
    .ab-pct { font-size:12px; font-weight:600; color:var(--text-primary); min-width:36px; text-align:right; }
    .table-wrap { overflow-x:auto; }
    .rpt-table { width:100%; border-collapse:collapse; font-size:13px; }
    .rpt-table th { padding:8px 12px; text-align:left; font-size:11px; font-weight:600; color:var(--text-tertiary); text-transform:uppercase; border-bottom:0.5px solid var(--border); background:var(--bg-secondary); white-space:nowrap; }
    .rpt-table td { padding:11px 12px; border-bottom:0.5px solid var(--border-light); vertical-align:middle; }
    .rpt-row { cursor:pointer; }
    .rpt-row:hover { background:var(--bg-secondary); }
    .rt-ticker { font-weight:700; color:var(--text-primary); }
    .rt-name { font-size:11px; color:var(--text-secondary); margin-top:1px; }
    .upside { font-size:12px; color:var(--text-secondary); white-space:nowrap; }
    .rpt-date { font-size:11px; color:var(--text-tertiary); white-space:nowrap; }
    .badge { font-size:10px; padding:3px 9px; border-radius:10px; font-weight:600; }
    .badge-buy  { background:#EAF3DE; color:#2E5C0E; }
    .badge-hold { background:#FEF3C7; color:#854F0B; }
    .badge-sell { background:#FEE2E2; color:#991B1B; }
  `]
})
export class PortfolioComponent implements OnInit {
  reports: StockReport[] = [];
  loading = true;

  constructor(private researchService: ResearchService, private router: Router) {}

  ngOnInit(): void {
    this.researchService.getAllReports(1, 100).subscribe({
      next:  r  => { this.reports = r; this.loading = false; },
      error: () => { this.loading = false; }
    });
  }

  get buyReports() {
    return this.reports
      .filter(r => r.recommendation === 'Buy' && r.isComplete)
      .sort((a, b) => b.allocationPercent - a.allocationPercent);
  }

  get counts() {
    return {
      buy:  this.reports.filter(r => r.recommendation === 'Buy').length,
      hold: this.reports.filter(r => r.recommendation === 'Hold').length,
      sell: this.reports.filter(r => r.recommendation === 'Sell').length
    };
  }

  get avgAllocation() {
    const buys = this.reports.filter(r => r.recommendation === 'Buy');
    return buys.length ? buys.reduce((s, r) => s + r.allocationPercent, 0) / buys.length : 0;
  }

  goReport(ticker: string)      { this.router.navigate(['/research', ticker]); }
  formatUpside(min: number, max: number) {
    return `${min >= 0 ? '+' : ''}${min}% / ${max >= 0 ? '+' : ''}${max}%`;
  }
  riskColor(s: number)          { return s <= 4 ? '#16a34a' : s <= 6 ? '#ca8a04' : '#dc2626'; }
  recColor(rec: string)         { return rec === 'Buy' ? '#16a34a' : rec === 'Sell' ? '#dc2626' : '#ca8a04'; }
  badgeClass(rec: string)       { return 'badge badge-' + (rec || '').toLowerCase(); }
}
