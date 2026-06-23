import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { CalibrationService } from '../../core/services/calibration.service';
import { CalibrationDashboard, CalibrationStats } from '../../core/models/models';

@Component({
  selector: 'app-calibration',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <div class="cal-page">

      <div class="cal-header">
        <div>
          <h1>Track Record</h1>
          <p class="cal-sub">
            How often this system's past Buy / Hold / Sell calls turned out to be right —
            graded against actual price movement, not self-reported.
          </p>
        </div>
        <button class="btn-run" (click)="runNow()" [disabled]="running">
          {{ running ? '⏳ Checking…' : '↻ Check now' }}
        </button>
      </div>

      <!-- Methodology note — always visible, this is the credibility feature, so the method must be transparent -->
      <div class="method-note">
        <strong>How this is graded:</strong> each completed report is checked at 7, 30, and 90 days
        after the call, using the live price at that point. A move smaller than ±2% is treated as
        noise and excluded from the hit rate. A <strong>Hold</strong> is graded correct only if the
        price stayed roughly flat — a big move either direction makes it incorrect, since "nothing
        dramatic happens" was the actual prediction. Sample sizes are always shown — a rate based
        on 3 calls means something very different from one based on 300.
      </div>

      <div class="loading-state" *ngIf="loading">
        <div class="spinner"></div>
        <span>Loading track record…</span>
      </div>

      <div class="error-state" *ngIf="error && !loading">
        <span>⚠ {{ error }}</span>
        <button class="btn-retry" (click)="load()">Retry</button>
      </div>

      <div *ngIf="dashboard && !loading">

        <!-- Overall sample summary -->
        <div class="summary-strip">
          <div class="summary-chip">
            <span class="chip-num">{{ dashboard.totalReportsTracked }}</span>
            <span class="chip-label">Reports tracked</span>
          </div>
          <div class="summary-chip muted">
            <span class="chip-num">{{ dashboard.pendingCheckCount }}</span>
            <span class="chip-label">Checkpoints not yet due</span>
          </div>
          <div class="summary-meta">Last checked {{ dashboard.generatedAt | date:'dd-MMM HH:mm' }}</div>
        </div>

        <div class="empty-state" *ngIf="dashboard.totalReportsTracked === 0">
          No completed reports yet. Run a stock analysis from the Research tab — once
          a report is 7+ days old, it becomes eligible for grading here.
        </div>

        <!-- Hit rate by horizon -->
        <div class="section-card" *ngIf="dashboard.totalReportsTracked > 0">
          <div class="sc-title">Directional Hit Rate by Horizon</div>
          <div class="horizon-grid">
            <div class="horizon-card" *ngFor="let s of dashboard.statsByHorizon">
              <div class="hc-days">{{ s.horizonDays }}-day</div>
              <div class="hc-rate" [style.color]="rateColor(s.hitRatePercent)">
                {{ s.hitRatePercent !== null ? (s.hitRatePercent + '%') : '—' }}
              </div>
              <div class="hc-sample" *ngIf="s.hitRatePercent !== null">
                {{ s.correctCount }} correct / {{ s.incorrectCount }} incorrect
                <span *ngIf="s.inconclusiveCount > 0">· {{ s.inconclusiveCount }} inconclusive</span>
              </div>
              <div class="hc-sample" *ngIf="s.hitRatePercent === null">
                Not enough decisive calls graded yet ({{ s.totalGraded }} graded, all inconclusive)
              </div>
              <div class="hc-range" *ngIf="s.totalGraded > 0">
                {{ s.withinRangeCount }}/{{ s.totalGraded }} landed inside the report's own predicted range
              </div>
            </div>
          </div>
        </div>

        <!-- Hit rate by recommendation x horizon -->
        <div class="section-card" *ngIf="dashboard.totalReportsTracked > 0">
          <div class="sc-title">Hit Rate by Call Type</div>
          <div class="table-wrap">
            <table class="rec-table">
              <thead>
                <tr>
                  <th>Call</th>
                  <th *ngFor="let h of horizons">{{ h }}-day</th>
                </tr>
              </thead>
              <tbody>
                <tr *ngFor="let rec of recommendations">
                  <td><span class="rec-badge" [class]="badgeClass(rec)">{{ rec }}</span></td>
                  <td *ngFor="let h of horizons">
                    <ng-container *ngIf="statFor(rec, h) as s">
                      <span *ngIf="s.hitRatePercent !== null" [style.color]="rateColor(s.hitRatePercent)" class="rec-rate">
                        {{ s.hitRatePercent }}%
                      </span>
                      <span *ngIf="s.hitRatePercent === null" class="rec-rate muted">—</span>
                      <span class="rec-n">(n={{ s.correctCount + s.incorrectCount }})</span>
                    </ng-container>
                  </td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>

        <!-- Recent graded checks -->
        <div class="section-card" *ngIf="dashboard.recentChecks.length">
          <div class="sc-title">Recently Graded Calls</div>
          <div class="table-wrap">
            <table class="checks-table">
              <thead>
                <tr>
                  <th>Ticker</th><th>Call</th><th>Horizon</th>
                  <th>Price at call</th><th>Price at check</th><th>Actual move</th>
                  <th>Outcome</th><th>In predicted range?</th>
                </tr>
              </thead>
              <tbody>
                <tr *ngFor="let c of dashboard.recentChecks" class="check-row">
                  <td><a [routerLink]="['/research', c.ticker]" class="ticker-link">{{ c.ticker }}</a></td>
                  <td><span class="rec-badge" [class]="badgeClass(c.recommendation)">{{ c.recommendation }}</span></td>
                  <td>{{ c.horizonDays }}d</td>
                  <td>₹{{ c.priceAtCall | number:'1.0-2' }}</td>
                  <td>₹{{ c.priceAtCheck | number:'1.0-2' }}</td>
                  <td [class.pos]="c.actualChangePercent >= 0" [class.neg]="c.actualChangePercent < 0">
                    {{ c.actualChangePercent >= 0 ? '+' : '' }}{{ c.actualChangePercent | number:'1.1-1' }}%
                  </td>
                  <td><span class="outcome-pill" [class]="outcomeClass(c.directionOutcome)">{{ c.directionOutcome }}</span></td>
                  <td>{{ c.withinPredictedRange ? '✓' : '✗' }}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>

      </div>
    </div>
  `,
  styles: [`
    .cal-page { padding: 24px; max-width: 1180px; }
    .cal-header { display: flex; align-items: flex-start; justify-content: space-between; gap: 16px; margin-bottom: 14px; flex-wrap: wrap; }
    .cal-header h1 { font-size: 20px; font-weight: 700; color: var(--text-primary); margin: 0 0 4px; }
    .cal-sub { font-size: 13px; color: var(--text-secondary); margin: 0; max-width: 560px; line-height: 1.5; }
    .btn-run { padding: 9px 16px; background: #1D4ED8; color: #fff; border: none; border-radius: 8px; font-size: 13px; font-weight: 500; cursor: pointer; white-space: nowrap; }
    .btn-run:hover:not(:disabled) { background: #1e40af; }
    .btn-run:disabled { opacity: 0.6; cursor: wait; }

    .method-note {
      background: #EFF6FF; border: 0.5px solid #BFDBFE; color: #1E3A8A;
      border-radius: 10px; padding: 12px 14px; font-size: 12.5px; line-height: 1.6;
      margin-bottom: 18px;
    }

    .loading-state { display: flex; align-items: center; gap: 12px; padding: 40px; color: var(--text-secondary); font-size: 14px; }
    .spinner { width: 22px; height: 22px; border: 3px solid var(--bg-secondary); border-top-color: #1D4ED8; border-radius: 50%; animation: spin 0.8s linear infinite; flex-shrink: 0; }
    @keyframes spin { to { transform: rotate(360deg); } }

    .error-state { display: flex; align-items: center; gap: 14px; padding: 20px; background: #FEF2F2; border: 0.5px solid #FECACA; border-radius: 10px; color: #991B1B; font-size: 13px; }
    .btn-retry { padding: 6px 14px; background: #DC2626; color: #fff; border: none; border-radius: 8px; font-size: 12px; cursor: pointer; }

    .summary-strip { display: flex; align-items: center; gap: 12px; margin-bottom: 16px; flex-wrap: wrap; }
    .summary-chip { display: flex; flex-direction: column; align-items: center; padding: 10px 16px; background: var(--bg-primary); border: 0.5px solid var(--border); border-radius: 10px; min-width: 110px; }
    .summary-chip.muted { opacity: 0.75; }
    .chip-num { font-size: 22px; font-weight: 700; color: var(--text-primary); }
    .chip-label { font-size: 10.5px; color: var(--text-secondary); white-space: nowrap; }
    .summary-meta { font-size: 11px; color: var(--text-tertiary); margin-left: auto; }

    .empty-state { padding: 40px; text-align: center; color: var(--text-secondary); font-size: 13px; background: var(--bg-secondary); border-radius: 10px; line-height: 1.6; }

    .section-card { background: var(--bg-primary); border: 0.5px solid var(--border); border-radius: 12px; padding: 16px; margin-bottom: 16px; }
    .sc-title { font-size: 14px; font-weight: 600; color: var(--text-primary); margin-bottom: 14px; }

    .horizon-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 12px; }
    .horizon-card { background: var(--bg-secondary); border: 0.5px solid var(--border); border-radius: 10px; padding: 14px; }
    .hc-days { font-size: 11px; font-weight: 600; color: var(--text-tertiary); text-transform: uppercase; letter-spacing: 0.05em; margin-bottom: 6px; }
    .hc-rate { font-size: 28px; font-weight: 700; margin-bottom: 4px; }
    .hc-sample { font-size: 11.5px; color: var(--text-secondary); margin-bottom: 4px; line-height: 1.4; }
    .hc-range { font-size: 11px; color: var(--text-tertiary); }

    .table-wrap { overflow-x: auto; }
    .rec-table, .checks-table { width: 100%; border-collapse: collapse; font-size: 12.5px; }
    .rec-table th, .checks-table th { padding: 8px 10px; text-align: left; font-size: 10.5px; font-weight: 600; color: var(--text-tertiary); text-transform: uppercase; border-bottom: 0.5px solid var(--border); background: var(--bg-secondary); white-space: nowrap; }
    .rec-table td, .checks-table td { padding: 9px 10px; border-bottom: 0.5px solid var(--border-light); white-space: nowrap; }
    .check-row:hover { background: var(--bg-secondary); }

    .rec-badge { font-size: 10px; padding: 2px 8px; border-radius: 10px; font-weight: 600; }
    .rec-badge.badge-buy  { background: #EAF3DE; color: #2E5C0E; }
    .rec-badge.badge-hold { background: #FEF3C7; color: #854F0B; }
    .rec-badge.badge-sell { background: #FEE2E2; color: #991B1B; }

    .rec-rate { font-weight: 600; }
    .rec-rate.muted { color: var(--text-tertiary); font-weight: 400; }
    .rec-n { font-size: 10.5px; color: var(--text-tertiary); margin-left: 4px; }

    .ticker-link { color: #1D4ED8; text-decoration: none; font-weight: 600; }
    .ticker-link:hover { text-decoration: underline; }
    .pos { color: #16a34a; } .neg { color: #dc2626; }

    .outcome-pill { font-size: 10px; padding: 2px 8px; border-radius: 10px; font-weight: 600; }
    .outcome-pill.outcome-correct     { background: #EAF3DE; color: #2E5C0E; }
    .outcome-pill.outcome-incorrect   { background: #FEE2E2; color: #991B1B; }
    .outcome-pill.outcome-inconclusive{ background: var(--bg-tertiary); color: var(--text-tertiary); }
  `]
})
export class CalibrationComponent implements OnInit {
  dashboard: CalibrationDashboard | null = null;
  loading = false;
  running = false;
  error = '';

  horizons = [7, 30, 90];
  recommendations = ['Buy', 'Hold', 'Sell'];

  constructor(private calibrationService: CalibrationService) {}

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading = true;
    this.error = '';
    this.calibrationService.getDashboard().subscribe({
      next: res => { this.dashboard = res; this.loading = false; },
      error: err => {
        this.loading = false;
        this.error = err?.message || 'Could not load track record — check the API connection.';
      }
    });
  }

  runNow(): void {
    this.running = true;
    this.calibrationService.runNow().subscribe({
      next: () => { this.running = false; this.load(); },
      error: () => { this.running = false; }
    });
  }

  statFor(recommendation: string, horizonDays: number): CalibrationStats | undefined {
    return this.dashboard?.statsByRecommendationAndHorizon.find(
      s => s.recommendationFilter === recommendation && s.horizonDays === horizonDays
    );
  }

  rateColor(rate: number | null): string {
    if (rate === null) return 'var(--text-tertiary)';
    if (rate >= 60) return '#16a34a';
    if (rate >= 45) return '#ca8a04';
    return '#dc2626';
  }

  badgeClass(rec: string): string {
    return 'badge-' + (rec || '').toLowerCase();
  }

  outcomeClass(outcome: string): string {
    return 'outcome-' + (outcome || '').toLowerCase();
  }
}
