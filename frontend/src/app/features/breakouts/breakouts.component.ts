import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { BreakoutService } from '../../core/services/breakout.service';
import { BreakoutScanResult } from '../../core/models/models';

type SideFilter = 'both' | 'bull' | 'bear';

@Component({
  selector: 'app-breakouts',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
    <div class="brk-page">

      <!-- Header -->
      <div class="brk-header">
        <div>
          <h1>Breakout Scanner</h1>
          <p class="brk-sub">
            Technical breakout / breakdown screen across {{ result?.stocksScanned || '~85' }} liquid NSE/BSE stocks.
          </p>
        </div>
        <div class="brk-actions">
          <label class="threshold-label">
            Min signal strength
            <select [(ngModel)]="minSignalScore" class="threshold-select" [disabled]="loading">
              <option [value]="40">40 — show more (noisier)</option>
              <option [value]="60">60 — balanced (default)</option>
              <option [value]="75">75 — strict (fewer, stronger)</option>
            </select>
          </label>
          <button class="btn-scan" (click)="runScan()" [disabled]="loading">
            {{ loading ? '⏳ Scanning…' : '▶ Run Scan' }}
          </button>
        </div>
      </div>

      <!-- Risk disclosure — always visible, not hidden in fine print -->
      <div class="risk-banner">
        ⚠ <strong>This is a technical pattern screen, not investment advice or a profit guarantee.</strong>
        Breakouts and breakdowns frequently fail ("false breakouts" are common). Every candidate below
        shows its confirming evidence and a suggested stop-loss — use them to manage risk, not to chase a sure thing.
      </div>

      <!-- Loading -->
      <div class="loading-state" *ngIf="loading">
        <div class="spinner"></div>
        <span>Scanning {{ scanUniverseSize }} stocks across NSE/BSE for breakout setups…</span>
      </div>

      <!-- Error -->
      <div class="error-state" *ngIf="error && !loading">
        <span>⚠ {{ error }}</span>
        <button class="btn-retry" (click)="runScan()">Retry</button>
      </div>

      <!-- Results -->
      <div *ngIf="result && !loading">

        <!-- Summary strip -->
        <div class="summary-strip">
          <div class="summary-chip">
            <span class="chip-num">{{ result.bullishBreakouts.length }}</span>
            <span class="chip-label">🟢 Bullish breakouts</span>
          </div>
          <div class="summary-chip">
            <span class="chip-num">{{ result.bearishBreakdowns.length }}</span>
            <span class="chip-label">🔴 Bearish breakdowns</span>
          </div>
          <div class="summary-chip muted">
            <span class="chip-num">{{ result.stocksScanned }}</span>
            <span class="chip-label">Stocks scanned</span>
          </div>
          <div class="summary-chip muted" *ngIf="result.stocksWithNoSignal > 0">
            <span class="chip-num">{{ result.stocksWithNoSignal }}</span>
            <span class="chip-label">No breakout right now</span>
          </div>
          <div class="summary-chip error" *ngIf="result.stocksFailed > 0">
            <span class="chip-num">{{ result.stocksFailed }}</span>
            <span class="chip-label">⚠ Couldn't fetch data</span>
          </div>
          <div class="summary-meta">
            Scanned {{ result.scannedAt | date:'dd-MMM HH:mm' }} · took {{ result.durationSeconds }}s
          </div>
        </div>

        <!-- Explain a quiet scan instead of leaving it ambiguous -->
        <div class="quiet-note"
          *ngIf="result.bullishBreakouts.length === 0 && result.bearishBreakdowns.length === 0 && result.stocksFailed === 0">
          No stocks crossed the {{ minSignalScore }} signal-strength threshold this scan — and nothing failed
          to fetch. That's a normal outcome: clean breakouts/breakdowns (a fresh 20-day high or low,
          confirmed by volume) don't happen across the whole universe every day. Try lowering the
          threshold to 40, or re-run later in the session.
        </div>

        <!-- Filter tabs -->
        <div class="side-tabs">
          <button class="side-tab" [class.active]="sideFilter==='both'" (click)="sideFilter='both'">
            All ({{ result.bullishBreakouts.length + result.bearishBreakdowns.length }})
          </button>
          <button class="side-tab bull" [class.active]="sideFilter==='bull'" (click)="sideFilter='bull'">
            🟢 Bullish — Buy setups ({{ result.bullishBreakouts.length }})
          </button>
          <button class="side-tab bear" [class.active]="sideFilter==='bear'" (click)="sideFilter='bear'">
            🔴 Bearish — Sell/Exit setups ({{ result.bearishBreakdowns.length }})
          </button>
        </div>

        <!-- Bullish section -->
        <div class="side-section" *ngIf="sideFilter==='both' || sideFilter==='bull'">
          <div class="side-section-title bull-title" *ngIf="sideFilter==='both'">
            🟢 Bullish Breakouts — potential buy setups
          </div>
          <div class="candidate-grid" *ngIf="result.bullishBreakouts.length">
            <div class="candidate-card bull-card" *ngFor="let c of result.bullishBreakouts">
              <div class="cc-top">
                <div class="cc-name">
                  <a [routerLink]="['/research', c.ticker]" class="cc-ticker">{{ c.ticker }}</a>
                  <span class="cc-company">{{ c.name }}</span>
                </div>
                <div class="cc-score" [style.color]="scoreColor(c.signalScore)">{{ c.signalScore }}</div>
              </div>
              <div class="cc-meta">
                <span class="cc-sector">{{ c.sector }}</span>
                <span class="cc-price">₹{{ c.currentPrice | number:'1.0-2' }}</span>
                <span class="cc-change pos" [class.neg]="c.dayChangePercent < 0">
                  {{ c.dayChangePercent >= 0 ? '+' : '' }}{{ c.dayChangePercent | number:'1.1-1' }}%
                </span>
              </div>

              <div class="cc-levels">
                <div class="level-row">
                  <span class="level-label">Broke above resistance</span>
                  <span class="level-val">₹{{ c.triggerLevel | number:'1.0-2' }} (+{{ c.breakoutPercent | number:'1.1-1' }}%)</span>
                </div>
                <div class="level-row">
                  <span class="level-label">Suggested stop-loss</span>
                  <span class="level-val stop">₹{{ c.suggestedStopLoss | number:'1.0-2' }}</span>
                </div>
                <div class="level-row">
                  <span class="level-label">Measured-move target</span>
                  <span class="level-val target">₹{{ c.suggestedTarget | number:'1.0-2' }}</span>
                </div>
              </div>

              <div class="cc-confirms">
                <span class="confirm-pill" [class.yes]="c.volumeRatio >= 1.3">
                  Vol {{ c.volumeRatio | number:'1.1-1' }}x
                </span>
                <span class="confirm-pill" [class.yes]="c.macdConfirms">MACD</span>
                <span class="confirm-pill" [class.yes]="c.trendConfirms">Trend</span>
                <span class="confirm-pill" [class.yes]="c.rsi > 50 && c.rsi < 75">RSI {{ c.rsi | number:'1.0-0' }}</span>
              </div>

              <details class="cc-evidence">
                <summary>Why this triggered ({{ c.evidence.length }} factors)</summary>
                <ul>
                  <li *ngFor="let e of c.evidence">{{ e }}</li>
                </ul>
              </details>
            </div>
          </div>
          <div class="empty-side" *ngIf="!result.bullishBreakouts.length">
            No bullish breakouts cleared the {{ minSignalScore }} signal-strength threshold right now.
            Try lowering the threshold or re-run the scan later.
          </div>
        </div>

        <!-- Bearish section -->
        <div class="side-section" *ngIf="sideFilter==='both' || sideFilter==='bear'">
          <div class="side-section-title bear-title" *ngIf="sideFilter==='both'">
            🔴 Bearish Breakdowns — potential sell / exit setups
          </div>
          <div class="candidate-grid" *ngIf="result.bearishBreakdowns.length">
            <div class="candidate-card bear-card" *ngFor="let c of result.bearishBreakdowns">
              <div class="cc-top">
                <div class="cc-name">
                  <a [routerLink]="['/research', c.ticker]" class="cc-ticker">{{ c.ticker }}</a>
                  <span class="cc-company">{{ c.name }}</span>
                </div>
                <div class="cc-score" [style.color]="scoreColor(c.signalScore)">{{ c.signalScore }}</div>
              </div>
              <div class="cc-meta">
                <span class="cc-sector">{{ c.sector }}</span>
                <span class="cc-price">₹{{ c.currentPrice | number:'1.0-2' }}</span>
                <span class="cc-change neg" [class.pos]="c.dayChangePercent >= 0">
                  {{ c.dayChangePercent >= 0 ? '+' : '' }}{{ c.dayChangePercent | number:'1.1-1' }}%
                </span>
              </div>

              <div class="cc-levels">
                <div class="level-row">
                  <span class="level-label">Broke below support</span>
                  <span class="level-val">₹{{ c.triggerLevel | number:'1.0-2' }} (-{{ c.breakoutPercent | number:'1.1-1' }}%)</span>
                </div>
                <div class="level-row">
                  <span class="level-label">Suggested stop-loss</span>
                  <span class="level-val stop">₹{{ c.suggestedStopLoss | number:'1.0-2' }}</span>
                </div>
                <div class="level-row">
                  <span class="level-label">Measured-move target</span>
                  <span class="level-val target">₹{{ c.suggestedTarget | number:'1.0-2' }}</span>
                </div>
              </div>

              <div class="cc-confirms">
                <span class="confirm-pill" [class.yes]="c.volumeRatio >= 1.3">
                  Vol {{ c.volumeRatio | number:'1.1-1' }}x
                </span>
                <span class="confirm-pill" [class.yes]="c.macdConfirms">MACD</span>
                <span class="confirm-pill" [class.yes]="c.trendConfirms">Trend</span>
                <span class="confirm-pill" [class.yes]="c.rsi < 50 && c.rsi > 25">RSI {{ c.rsi | number:'1.0-0' }}</span>
              </div>

              <details class="cc-evidence">
                <summary>Why this triggered ({{ c.evidence.length }} factors)</summary>
                <ul>
                  <li *ngFor="let e of c.evidence">{{ e }}</li>
                </ul>
              </details>
            </div>
          </div>
          <div class="empty-side" *ngIf="!result.bearishBreakdowns.length">
            No bearish breakdowns cleared the {{ minSignalScore }} signal-strength threshold right now.
            Try lowering the threshold or re-run the scan later.
          </div>
        </div>
      </div>

      <!-- First-load empty state -->
      <div class="first-load" *ngIf="!result && !loading && !error">
        <div class="fl-icon">📡</div>
        <p>Run a scan to screen the universe for live breakout and breakdown setups.</p>
        <button class="btn-scan" (click)="runScan()">▶ Run Scan</button>
      </div>
    </div>
  `,
  styles: [`
    .brk-page { padding: 24px; max-width: 1280px; }
    .brk-header { display: flex; align-items: flex-start; justify-content: space-between; gap: 16px; margin-bottom: 14px; flex-wrap: wrap; }
    .brk-header h1 { font-size: 20px; font-weight: 700; color: var(--text-primary); margin: 0 0 4px; }
    .brk-sub { font-size: 13px; color: var(--text-secondary); margin: 0; }
    .brk-actions { display: flex; align-items: center; gap: 10px; }
    .threshold-label { display: flex; flex-direction: column; gap: 3px; font-size: 11px; color: var(--text-tertiary); }
    .threshold-select { padding: 6px 8px; border-radius: 8px; border: 0.5px solid var(--border); background: var(--bg-secondary); color: var(--text-primary); font-size: 12px; }
    .btn-scan { padding: 9px 18px; background: #1D4ED8; color: #fff; border: none; border-radius: 8px; font-size: 13px; font-weight: 500; cursor: pointer; white-space: nowrap; }
    .btn-scan:hover:not(:disabled) { background: #1e40af; }
    .btn-scan:disabled { opacity: 0.6; cursor: wait; }

    .risk-banner {
      background: #FFFBEB; border: 0.5px solid #FEF3C7; color: #92400E;
      border-radius: 10px; padding: 12px 14px; font-size: 12.5px; line-height: 1.55;
      margin-bottom: 18px;
    }

    .loading-state { display: flex; align-items: center; gap: 12px; padding: 40px; color: var(--text-secondary); font-size: 14px; }
    .spinner { width: 22px; height: 22px; border: 3px solid var(--bg-secondary); border-top-color: #1D4ED8; border-radius: 50%; animation: spin 0.8s linear infinite; flex-shrink: 0; }
    @keyframes spin { to { transform: rotate(360deg); } }

    .error-state { display: flex; align-items: center; gap: 14px; padding: 20px; background: #FEF2F2; border: 0.5px solid #FECACA; border-radius: 10px; color: #991B1B; font-size: 13px; }
    .btn-retry { padding: 6px 14px; background: #DC2626; color: #fff; border: none; border-radius: 8px; font-size: 12px; cursor: pointer; }

    .summary-strip { display: flex; align-items: center; gap: 12px; margin-bottom: 16px; flex-wrap: wrap; }
    .summary-chip { display: flex; flex-direction: column; align-items: center; padding: 10px 16px; background: var(--bg-primary); border: 0.5px solid var(--border); border-radius: 10px; min-width: 90px; }
    .summary-chip.muted { opacity: 0.75; }
    .summary-chip.error { border-color: #FECACA; background: #FEF2F2; }
    .summary-chip.error .chip-num { color: #991B1B; }
    .summary-chip.error .chip-label { color: #991B1B; }

    .quiet-note {
      background: var(--bg-secondary); border: 0.5px solid var(--border);
      border-radius: 10px; padding: 12px 14px; font-size: 12.5px;
      color: var(--text-secondary); line-height: 1.55; margin-bottom: 16px;
    }
    .chip-num { font-size: 22px; font-weight: 700; color: var(--text-primary); }
    .chip-label { font-size: 10.5px; color: var(--text-secondary); white-space: nowrap; }
    .summary-meta { font-size: 11px; color: var(--text-tertiary); margin-left: auto; }

    .side-tabs { display: flex; gap: 6px; margin-bottom: 18px; flex-wrap: wrap; }
    .side-tab { padding: 7px 14px; border-radius: 20px; font-size: 12.5px; border: 0.5px solid var(--border); background: var(--bg-secondary); color: var(--text-secondary); cursor: pointer; }
    .side-tab.active { background: var(--bg-info); color: var(--text-info); border-color: var(--border-info); font-weight: 500; }
    .side-tab.bull.active { background: #EAF3DE; color: #2E5C0E; border-color: #BBD99B; }
    .side-tab.bear.active { background: #FEE2E2; color: #991B1B; border-color: #FECACA; }

    .side-section { margin-bottom: 26px; }
    .side-section-title { font-size: 14px; font-weight: 600; margin-bottom: 12px; }
    .bull-title { color: #2E5C0E; }
    .bear-title { color: #991B1B; }

    .candidate-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 12px; }
    .candidate-card { background: var(--bg-primary); border-radius: 12px; padding: 14px; border: 0.5px solid var(--border); }
    .bull-card { border-left: 3px solid #16a34a; }
    .bear-card { border-left: 3px solid #dc2626; }

    .cc-top { display: flex; justify-content: space-between; align-items: flex-start; margin-bottom: 8px; gap: 8px; }
    .cc-name { display: flex; flex-direction: column; gap: 1px; min-width: 0; }
    .cc-ticker { font-size: 15px; font-weight: 700; color: #1D4ED8; text-decoration: none; }
    .cc-ticker:hover { text-decoration: underline; }
    .cc-company { font-size: 11px; color: var(--text-secondary); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; max-width: 200px; }
    .cc-score { font-size: 20px; font-weight: 700; flex-shrink: 0; }

    .cc-meta { display: flex; align-items: center; gap: 10px; margin-bottom: 10px; font-size: 12px; flex-wrap: wrap; }
    .cc-sector { color: var(--text-tertiary); background: var(--bg-secondary); padding: 2px 8px; border-radius: 8px; }
    .cc-price { font-weight: 600; color: var(--text-primary); }
    .cc-change.pos { color: #16a34a; } .cc-change.neg { color: #dc2626; }

    .cc-levels { display: flex; flex-direction: column; gap: 4px; margin-bottom: 10px; padding: 8px 10px; background: var(--bg-secondary); border-radius: 8px; }
    .level-row { display: flex; justify-content: space-between; font-size: 12px; }
    .level-label { color: var(--text-secondary); }
    .level-val { font-weight: 600; color: var(--text-primary); }
    .level-val.stop { color: #dc2626; }
    .level-val.target { color: #16a34a; }

    .cc-confirms { display: flex; gap: 6px; margin-bottom: 8px; flex-wrap: wrap; }
    .confirm-pill { font-size: 10.5px; padding: 3px 8px; border-radius: 10px; background: var(--bg-tertiary); color: var(--text-tertiary); }
    .confirm-pill.yes { background: #EAF3DE; color: #2E5C0E; }

    .cc-evidence { font-size: 12px; color: var(--text-secondary); }
    .cc-evidence summary { cursor: pointer; color: #1D4ED8; font-size: 11.5px; }
    .cc-evidence ul { margin: 6px 0 0; padding-left: 16px; }
    .cc-evidence li { margin-bottom: 3px; line-height: 1.4; }

    .empty-side { padding: 24px; text-align: center; color: var(--text-secondary); font-size: 13px; background: var(--bg-secondary); border-radius: 10px; }

    .first-load { display: flex; flex-direction: column; align-items: center; gap: 12px; padding: 60px 20px; text-align: center; }
    .fl-icon { font-size: 40px; }
    .first-load p { color: var(--text-secondary); font-size: 14px; max-width: 420px; }
  `]
})
export class BreakoutsComponent implements OnInit {
  result: BreakoutScanResult | null = null;
  loading = false;
  error = '';
  minSignalScore = 60;
  sideFilter: SideFilter = 'both';
  scanUniverseSize = '~85';

  constructor(private breakoutService: BreakoutService) {}

  ngOnInit(): void {
    // Don't auto-scan on load — scanning ~85 stocks is a deliberate, on-demand
    // action, not something to fire automatically every time the tab opens.
  }

  runScan(): void {
    this.loading = true;
    this.error = '';
    this.breakoutService.scan(Number(this.minSignalScore)).subscribe({
      next: res => { this.result = res; this.loading = false; },
      error: err => {
        this.loading = false;
        this.error = err?.message || 'Scan failed — check the API connection in Diagnostics.';
      }
    });
  }

  scoreColor(score: number): string {
    if (score >= 80) return '#16a34a';
    if (score >= 60) return '#ca8a04';
    return '#dc2626';
  }
}
