import { Component, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Subject, debounceTime, distinctUntilChanged, switchMap, of, takeUntil } from 'rxjs';
import { ResearchService } from '../../../core/services/research.service';
import { StockSummary, TickerSearchResult } from '../../../core/models/models';

@Component({
  selector: 'app-research-page',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
    <!-- Hero search -->
    <div class="hero">
      <div class="hero-inner">
        <div class="hero-badge">⚡ 12-Agent AI Research Pipeline</div>
        <h1 class="hero-title">
          Indian Stock Research<br>
          <span class="hero-accent">Powered by 12 Specialist AI Agents</span>
        </h1>
        <p class="hero-sub">
          Enter any NSE / BSE ticker for a full research pipeline — fundamental, valuation,
          technical, macro, sentiment, risk, corporate actions and memory agents —
          with a final Buy / Hold / Sell verdict backed by live market data.
        </p>

        <!-- Main search bar -->
        <div class="search-hero">
          <div class="search-wrapper" [class.focused]="searchFocused">
            <span class="search-prefix">⌕</span>
            <input
              type="text"
              class="search-hero-input"
              placeholder="Search company, ticker, or ISIN — e.g. Paradeep Phosphates, RELIANCE, INE088F01024…"
              [(ngModel)]="ticker"
              (keyup.enter)="analyze()"
              (focus)="searchFocused = true"
              (blur)="onBlur()"
              (ngModelChange)="onInput($event)"
              autocomplete="off"
              spellcheck="false"
            />
            <button class="search-btn"
              [disabled]="!ticker.trim() || analyzing"
              (click)="analyze()">
              <span *ngIf="!analyzing">Analyze →</span>
              <span *ngIf="analyzing" class="spin">◌</span>
            </button>
          </div>

          <!-- Suggestions dropdown — live NSE/BSE search results -->
          <div class="search-dropdown" *ngIf="suggestions.length > 0 && searchFocused">
            <div class="sd-item" *ngFor="let s of suggestions" (mousedown)="pickSuggestion(s)">
              <div class="sd-left">
                <span class="sd-ticker">{{ s.symbol }}</span>
                <span class="sd-name">{{ s.name }}</span>
              </div>
              <div class="sd-right">
                <span class="sd-sector">{{ s.exchange }}</span>
              </div>
            </div>
          </div>
          <div class="search-loading" *ngIf="searching && searchFocused">Searching NSE/BSE…</div>
        </div>

        <!-- Quick picks -->
        <div class="quick-picks">
          <span class="qp-label">Quick picks:</span>
          <button class="qp-btn" *ngFor="let t of quickPicks" (click)="quickPick(t)">{{ t }}</button>
        </div>
      </div>
    </div>

    <!-- Universe grid -->
    <div class="universe-section" *ngIf="universe.length > 0">
      <div class="section-header">
        <h2 class="section-title">Coverage Universe</h2>
        <span class="section-count">{{ universe.length }} stocks · Live NSE/BSE data</span>
      </div>
      <div class="universe-grid">
        <div class="universe-card" *ngFor="let stock of universe"
          [routerLink]="['/research', stock.ticker]">
          <div class="uc-top">
            <div>
              <div class="uc-ticker">{{ stock.ticker }}</div>
              <div class="uc-name">{{ stock.name || stock.ticker }}</div>
            </div>
            <span class="uc-badge" [class]="badgeClass(stock.recommendation)">
              {{ stock.recommendation || 'Pending' }}
            </span>
          </div>
          <div class="uc-bottom">
            <div class="uc-price">
              {{ stock.price > 0 ? ('₹' + (stock.price | number:'1.0-2')) : 'Click to load' }}
              <span *ngIf="stock.price > 0"
                [class]="stock.priceChangePercent >= 0 ? 'pos' : 'neg'">
                {{ stock.priceChangePercent >= 0 ? '+' : '' }}{{ stock.priceChangePercent | number:'1.1-1' }}%
              </span>
            </div>
            <div class="uc-sector">{{ stock.sector }}</div>
          </div>
        </div>

        <!-- Add any ticker card -->
        <div class="universe-card add-card" (click)="promptNewTicker()">
          <div class="add-icon">＋</div>
          <div class="add-label">Analyze any stock</div>
          <div class="add-sub">Type any NSE/BSE ticker</div>
        </div>
      </div>
    </div>

    <!-- How it works — 13 agent steps -->
    <div class="pipeline-info">
      <h2 class="section-title">12-Agent Pipeline</h2>
      <div class="pipeline-steps">
        <div class="ps-item" *ngFor="let step of pipelineSteps; let i = index">
          <div class="ps-num">{{ i + 1 }}</div>
          <div class="ps-body">
            <div class="ps-name">{{ step.name }}</div>
            <div class="ps-desc">{{ step.desc }}</div>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .hero { background:linear-gradient(135deg,#0F172A 0%,#1E293B 60%,#0F2D5B 100%); padding:48px 32px 40px; color:#fff; }
    .hero-inner { max-width:700px; margin:0 auto; }
    .hero-badge { display:inline-flex; align-items:center; background:rgba(255,255,255,.1); border:0.5px solid rgba(255,255,255,.2); border-radius:20px; padding:4px 14px; font-size:12px; font-weight:500; color:rgba(255,255,255,.85); margin-bottom:16px; }
    .hero-title { font-size:28px; font-weight:700; line-height:1.3; margin-bottom:12px; }
    .hero-accent { color:#60A5FA; }
    .hero-sub { font-size:14px; color:rgba(255,255,255,.65); line-height:1.6; margin-bottom:28px; max-width:620px; }
    .search-hero { position:relative; margin-bottom:16px; }
    .search-wrapper { display:flex; align-items:center; background:rgba(255,255,255,.06); border:1.5px solid rgba(255,255,255,.18); border-radius:12px; padding:4px 6px 4px 16px; gap:10px; transition:border-color .15s,background .15s; }
    .search-wrapper.focused { border-color:#60A5FA; background:rgba(255,255,255,.1); }
    .search-prefix { color:rgba(255,255,255,.5); font-size:20px; line-height:1; }
    .search-hero-input { flex:1; background:transparent; border:none; outline:none; font-size:16px; color:#fff; padding:10px 0; }
    .search-hero-input::placeholder { color:rgba(255,255,255,.4); font-size:14px; }
    .search-btn { padding:10px 22px; background:#1D4ED8; color:#fff; border:none; border-radius:8px; font-size:14px; font-weight:500; cursor:pointer; min-width:110px; }
    .search-btn:hover:not(:disabled) { background:#1e40af; }
    .search-btn:disabled { opacity:.5; cursor:not-allowed; }
    .spin { display:inline-block; animation:spin .8s linear infinite; }
    @keyframes spin { to{transform:rotate(360deg)} }
    .search-dropdown { position:absolute; top:calc(100% + 6px); left:0; right:0; background:#1E293B; border:0.5px solid rgba(255,255,255,.15); border-radius:10px; z-index:300; overflow:hidden; box-shadow:0 8px 32px rgba(0,0,0,.4); }
    .sd-item { display:flex; align-items:center; justify-content:space-between; padding:10px 16px; cursor:pointer; gap:12px; border-bottom:0.5px solid rgba(255,255,255,.06); }
    .sd-item:last-child { border-bottom:none; }
    .sd-item:hover { background:rgba(255,255,255,.06); }
    .sd-left { display:flex; align-items:center; gap:12px; }
    .sd-ticker { font-size:13px; font-weight:700; color:#fff; min-width:64px; }
    .sd-name { font-size:12px; color:rgba(255,255,255,.6); }
    .sd-right { display:flex; align-items:center; gap:8px; }
    .sd-sector { font-size:11px; color:rgba(255,255,255,.45); }
    .sd-badge { font-size:10px; padding:2px 7px; border-radius:10px; font-weight:600; }
    .search-loading { position:absolute; top:calc(100% + 6px); left:0; right:0; background:#1E293B; border:0.5px solid rgba(255,255,255,.15); border-radius:10px; padding:10px 16px; font-size:12px; color:rgba(255,255,255,.6); z-index:300; }
    .quick-picks { display:flex; align-items:center; gap:8px; flex-wrap:wrap; }
    .qp-label { font-size:12px; color:rgba(255,255,255,.5); }
    .qp-btn { padding:4px 12px; border-radius:14px; font-size:12px; font-weight:600; background:rgba(255,255,255,.08); color:rgba(255,255,255,.8); border:0.5px solid rgba(255,255,255,.15); cursor:pointer; transition:all .12s; }
    .qp-btn:hover { background:rgba(96,165,250,.2); color:#60A5FA; border-color:#60A5FA; }
    .universe-section { padding:28px 28px 8px; }
    .section-header { display:flex; align-items:center; justify-content:space-between; margin-bottom:16px; }
    .section-title { font-size:16px; font-weight:600; color:var(--text-primary); }
    .section-count { font-size:12px; color:var(--text-tertiary); background:var(--bg-secondary); padding:3px 10px; border-radius:10px; }
    .universe-grid { display:grid; grid-template-columns:repeat(auto-fill,minmax(190px,1fr)); gap:10px; }
    .universe-card { background:var(--bg-primary); border:0.5px solid var(--border); border-radius:12px; padding:14px; cursor:pointer; transition:all .15s; text-decoration:none; display:block; }
    .universe-card:hover { border-color:#1D4ED8; box-shadow:0 4px 16px rgba(29,78,216,.08); transform:translateY(-1px); }
    .uc-top { display:flex; justify-content:space-between; align-items:flex-start; margin-bottom:12px; }
    .uc-ticker { font-size:15px; font-weight:700; color:var(--text-primary); }
    .uc-name { font-size:11px; color:var(--text-secondary); margin-top:2px; }
    .uc-bottom { display:flex; justify-content:space-between; align-items:flex-end; }
    .uc-price { font-size:13px; font-weight:500; color:var(--text-primary); display:flex; flex-direction:column; gap:2px; }
    .uc-sector { font-size:11px; color:var(--text-tertiary); text-align:right; }
    .pos { color:#16a34a; font-size:11px; } .neg { color:#dc2626; font-size:11px; }
    .uc-badge { font-size:10px; padding:2px 8px; border-radius:10px; font-weight:600; }
    .add-card { border-style:dashed; display:flex; flex-direction:column; align-items:center; justify-content:center; gap:4px; min-height:100px; color:var(--text-tertiary); }
    .add-card:hover { border-color:#1D4ED8; color:#1D4ED8; }
    .add-icon { font-size:24px; }
    .add-label { font-size:13px; font-weight:500; }
    .add-sub { font-size:11px; }
    .badge-buy { background:#EAF3DE; color:#2E5C0E; }
    .badge-hold { background:#FEF3C7; color:#854F0B; }
    .badge-sell { background:#FEE2E2; color:#991B1B; }
    .badge-pending { background:var(--bg-secondary); color:var(--text-tertiary); }
    .pipeline-info { padding:24px 28px 32px; }
    .pipeline-steps { display:grid; grid-template-columns:repeat(auto-fill,minmax(260px,1fr)); gap:10px; margin-top:14px; }
    .ps-item { display:flex; gap:12px; padding:12px 14px; background:var(--bg-primary); border:0.5px solid var(--border); border-radius:10px; }
    .ps-num { width:24px; height:24px; border-radius:50%; background:#1D4ED8; color:#fff; font-size:11px; font-weight:700; display:flex; align-items:center; justify-content:center; flex-shrink:0; }
    .ps-name { font-size:13px; font-weight:500; color:var(--text-primary); margin-bottom:3px; }
    .ps-desc { font-size:12px; color:var(--text-secondary); line-height:1.45; }
  `]
})
export class ResearchPageComponent implements OnInit, OnDestroy {
  ticker = '';
  analyzing = false;
  searching = false;
  searchFocused = false;
  universe: StockSummary[] = [];
  suggestions: TickerSearchResult[] = [];
  quickPicks = ['HAL', 'BEL', 'WAAREE', 'RELIANCE', 'TCS', 'INFY', 'ADANIGREEN'];

  private destroy$ = new Subject<void>();
  private searchInput$ = new Subject<string>();

  pipelineSteps = [
    { name: 'Data Ingestion',    desc: 'Fetches live price, financials and news from Yahoo Finance NSE/BSE feeds.' },
    { name: 'Data Validation',   desc: 'Verifies freshness, completeness, blocks analysis if quality is poor.' },
    { name: 'Fundamental',       desc: 'Revenue growth, margins, ROCE, cash flow and order book.' },
    { name: 'Valuation',         desc: 'DCF fair value, P/E, P/B vs sector peers.' },
    { name: 'Technical',         desc: 'RSI, MACD, SMA50/200 from live OHLCV data.' },
    { name: 'News & Sentiment',  desc: 'Live news headlines with keyword sentiment scoring.' },
    { name: 'Risk',              desc: 'Leverage, liquidity, downside and event risk scores.' },
    { name: 'Macro / Sector',    desc: 'India policy, capex cycle and sector tailwinds.' },
    { name: 'Corporate Actions', desc: 'Dividends, splits, bonuses from exchange data.' },
    { name: 'Memory',            desc: 'Compares against prior reports, detects thesis drift.' },
    { name: 'Breakout Context',  desc: 'Checks if this stock is at a live technical breakout/breakdown level right now.' },
    { name: 'Critic / Debate',   desc: 'Challenges agent assumptions, adjusts confidence.' },
    { name: 'Portfolio',         desc: 'Final Buy/Hold/Sell, 1-year range, allocation.' },
  ];

  constructor(private researchService: ResearchService, private router: Router) {}

  ngOnInit(): void {
    this.researchService.getUniverse().subscribe({
      next: data => this.universe = data,
      error: () => {}
    });

    // Live NSE/BSE search — debounced, queries the backend (Yahoo Finance) directly.
    // Not limited to the local watchlist universe, so company names like
    // "Paradeep Phosphates" or ISINs resolve correctly.
    this.searchInput$
      .pipe(
        debounceTime(300),
        distinctUntilChanged(),
        switchMap(q => {
          if (!q || q.trim().length < 2) return of([] as TickerSearchResult[]);
          this.searching = true;
          return this.researchService.searchTickers(q);
        }),
        takeUntil(this.destroy$)
      )
      .subscribe({
        next: results => { this.suggestions = results; this.searching = false; },
        error: () => { this.suggestions = []; this.searching = false; }
      });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  onInput(value: string): void {
    if (!value || value.trim().length < 2) { this.suggestions = []; this.searching = false; }
    this.searchInput$.next(value);
  }

  onBlur(): void {
    setTimeout(() => { this.searchFocused = false; }, 200);
  }

  pickSuggestion(s: TickerSearchResult): void {
    this.ticker = s.symbol;
    this.suggestions = [];
    this.analyze();
  }

  quickPick(t: string): void {
    this.ticker = t;
    this.analyze();
  }

  analyze(): void {
    // If a live search match is showing, use its exact symbol; otherwise treat
    // the raw input as a ticker (covers users who already know the symbol).
    const best = this.suggestions[0];
    const t = (best && best.name.toLowerCase().includes(this.ticker.trim().toLowerCase()))
      ? best.symbol
      : this.ticker.trim().toUpperCase();
    if (!t) return;
    this.router.navigate(['/research', t]);
  }

  promptNewTicker(): void {
    const t = prompt('Enter any NSE / BSE ticker symbol:');
    if (t?.trim()) this.router.navigate(['/research', t.trim().toUpperCase()]);
  }

  badgeClass(rec: string): string {
    const r = (rec || '').toLowerCase();
    if (r === 'buy')  return 'uc-badge badge-buy';
    if (r === 'hold') return 'uc-badge badge-hold';
    if (r === 'sell') return 'uc-badge badge-sell';
    return 'uc-badge badge-pending';
  }
}
