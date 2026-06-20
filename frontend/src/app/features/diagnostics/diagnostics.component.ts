import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';

interface CheckResult {
  ok: boolean;
  message: string;
  elapsedMs: number;
  endpoint: string;
}

interface HealthResponse {
  healthy: boolean;
  timestamp: string;
  environment: string;
  checks: Record<string, CheckResult>;
}

interface TickerTestResponse {
  ticker: string;
  overall: string;
  elapsed_ms: number;
  price_fetch: { ok: boolean; price?: number; source?: string; name?: string; error?: string };
  financials_fetch: { ok: boolean; quarter?: string; revenue?: number; pe?: number; error?: string };
  technicals_fetch: { ok: boolean; rsi?: number; sma50?: number; macd_bullish?: boolean; error?: string };
  news_fetch: { ok: boolean; count?: number; sample?: string };
}

@Component({
  selector: 'app-diagnostics',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="diag-page">
      <div class="diag-header">
        <h1>System Diagnostics</h1>
        <p class="diag-sub">Health checks for all external APIs — Yahoo Finance, Azure AI Foundry, live data feeds</p>
      </div>

      <!-- Action bar -->
      <div class="action-bar">
        <button class="btn-primary" [disabled]="loadingHealth" (click)="runFullHealth()">
          {{ loadingHealth ? '⏳ Running…' : '▶ Run Full Health Check' }}
        </button>
        <div class="ticker-test">
          <input type="text" class="ticker-input" [(ngModel)]="testTicker"
            placeholder="Test ticker e.g. HAL" (keyup.enter)="runTickerTest()"
            autocomplete="off" />
          <button class="btn-secondary" [disabled]="loadingTicker || !testTicker.trim()"
            (click)="runTickerTest()">
            {{ loadingTicker ? '⏳' : '⌕ Test Ticker' }}
          </button>
        </div>
        <button class="btn-secondary" (click)="runYahooTest()">
          🌐 Test Yahoo URLs
        </button>
      </div>

      <!-- Health status banner -->
      <div class="status-banner" *ngIf="health"
        [class.banner-ok]="health.healthy" [class.banner-fail]="!health.healthy">
        <span class="banner-icon">{{ health.healthy ? '✅' : '❌' }}</span>
        <span>{{ health.healthy ? 'All systems operational' : 'Some checks failed — see details below' }}</span>
        <span class="banner-time">Checked at {{ health.timestamp | date:'HH:mm:ss' }}</span>
      </div>

      <!-- Check results grid -->
      <div class="checks-grid" *ngIf="health">
        <div class="check-card" *ngFor="let check of checkEntries"
          [class.check-ok]="check.result.ok" [class.check-fail]="!check.result.ok">
          <div class="check-top">
            <span class="check-icon">{{ check.result.ok ? '✅' : '❌' }}</span>
            <span class="check-name">{{ formatCheckName(check.key) }}</span>
            <span class="check-ms">{{ check.result.elapsedMs }}ms</span>
          </div>
          <div class="check-msg">{{ check.result.message }}</div>
          <div class="check-endpoint">{{ check.result.endpoint }}</div>
        </div>
      </div>

      <!-- Ticker test results -->
      <div class="ticker-result" *ngIf="tickerResult">
        <div class="tr-header">
          <span class="tr-ticker">{{ tickerResult.ticker }}</span>
          <span class="tr-status"
            [class.ok]="tickerResult.overall === 'PASS'"
            [class.fail]="tickerResult.overall !== 'PASS'">
            {{ tickerResult.overall }}
          </span>
          <span class="tr-time">{{ tickerResult.elapsed_ms }}ms</span>
        </div>
        <div class="tr-grid">
          <div class="tr-item" [class.item-ok]="tickerResult.price_fetch.ok" [class.item-fail]="!tickerResult.price_fetch.ok">
            <div class="tr-item-title">📡 Price Fetch</div>
            <div *ngIf="tickerResult.price_fetch.ok" class="tr-item-data">
              ₹{{ tickerResult.price_fetch.price | number:'1.0-2' }} · {{ tickerResult.price_fetch.name }}<br>
              <small>{{ tickerResult.price_fetch.source }}</small>
            </div>
            <div *ngIf="!tickerResult.price_fetch.ok" class="tr-item-error">{{ tickerResult.price_fetch.error }}</div>
          </div>

          <div class="tr-item" [class.item-ok]="tickerResult.financials_fetch.ok" [class.item-fail]="!tickerResult.financials_fetch.ok">
            <div class="tr-item-title">📊 Financials</div>
            <div *ngIf="tickerResult.financials_fetch.ok" class="tr-item-data">
              Revenue ₹{{ tickerResult.financials_fetch.revenue | number:'1.0-0' }} Cr · P/E {{ tickerResult.financials_fetch.pe | number:'1.1-1' }}x<br>
              <small>Quarter: {{ tickerResult.financials_fetch.quarter }}</small>
            </div>
            <div *ngIf="!tickerResult.financials_fetch.ok" class="tr-item-error">{{ tickerResult.financials_fetch.error }}</div>
          </div>

          <div class="tr-item" [class.item-ok]="tickerResult.technicals_fetch.ok" [class.item-fail]="!tickerResult.technicals_fetch.ok">
            <div class="tr-item-title">📈 Technicals</div>
            <div *ngIf="tickerResult.technicals_fetch.ok" class="tr-item-data">
              RSI {{ tickerResult.technicals_fetch.rsi | number:'1.0-0' }} · SMA50 ₹{{ tickerResult.technicals_fetch.sma50 | number:'1.0-0' }}<br>
              <small>MACD {{ tickerResult.technicals_fetch.macd_bullish ? 'Bullish ▲' : 'Bearish ▼' }}</small>
            </div>
            <div *ngIf="!tickerResult.technicals_fetch.ok" class="tr-item-error">{{ tickerResult.technicals_fetch.error }}</div>
          </div>

          <div class="tr-item" [class.item-ok]="tickerResult.news_fetch.ok">
            <div class="tr-item-title">📰 News</div>
            <div class="tr-item-data">
              {{ tickerResult.news_fetch.count }} articles<br>
              <small>{{ tickerResult.news_fetch.sample }}</small>
            </div>
          </div>
        </div>
      </div>

      <!-- Raw JSON for Yahoo test -->
      <div class="raw-result" *ngIf="yahooResult">
        <div class="rr-title">Yahoo Finance URL Test</div>
        <pre class="rr-json">{{ yahooResult | json }}</pre>
      </div>

      <!-- API quick reference -->
      <div class="api-ref">
        <div class="ar-title">Diagnostic API Endpoints</div>
        <div class="ar-table">
          <div class="ar-row" *ngFor="let ep of apiEndpoints">
            <span class="ar-method">GET</span>
            <span class="ar-path">{{ ep.path }}</span>
            <span class="ar-desc">{{ ep.desc }}</span>
            <a class="ar-link" [href]="apiBase + ep.path" target="_blank">Open ↗</a>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .diag-page { padding:24px; max-width:1100px; }
    .diag-header { margin-bottom:20px; }
    .diag-header h1 { font-size:20px; font-weight:700; color:var(--text-primary); margin:0 0 4px; }
    .diag-sub { font-size:13px; color:var(--text-secondary); margin:0; }

    .action-bar { display:flex; align-items:center; gap:12px; margin-bottom:20px; flex-wrap:wrap; }
    .ticker-test { display:flex; gap:6px; }
    .ticker-input { padding:8px 12px; border:0.5px solid var(--border); border-radius:8px; background:var(--bg-secondary); color:var(--text-primary); font-size:13px; outline:none; width:160px; text-transform:uppercase; }
    .ticker-input:focus { border-color:#1D4ED8; }
    .ticker-input::placeholder { text-transform:none; }
    .btn-primary { padding:9px 18px; background:#1D4ED8; color:#fff; border:none; border-radius:8px; font-size:13px; font-weight:500; cursor:pointer; white-space:nowrap; }
    .btn-primary:hover:not(:disabled) { background:#1e40af; }
    .btn-primary:disabled { opacity:.5; cursor:not-allowed; }
    .btn-secondary { padding:9px 14px; background:var(--bg-secondary); border:0.5px solid var(--border); color:var(--text-primary); border-radius:8px; font-size:13px; cursor:pointer; white-space:nowrap; }
    .btn-secondary:hover:not(:disabled) { background:var(--bg-tertiary); }
    .btn-secondary:disabled { opacity:.5; cursor:not-allowed; }

    .status-banner { display:flex; align-items:center; gap:10px; padding:12px 16px; border-radius:10px; margin-bottom:16px; font-size:13px; font-weight:500; }
    .banner-ok   { background:#EAF3DE; color:#2E5C0E; border:0.5px solid #BBD99B; }
    .banner-fail { background:#FEE2E2; color:#991B1B; border:0.5px solid #FECACA; }
    .banner-icon { font-size:16px; }
    .banner-time { margin-left:auto; font-size:11px; font-weight:400; }

    .checks-grid { display:grid; grid-template-columns:repeat(auto-fill,minmax(280px,1fr)); gap:10px; margin-bottom:20px; }
    .check-card { border-radius:10px; padding:14px; border:0.5px solid; }
    .check-ok   { background:#F0FDF4; border-color:#BBF7D0; }
    .check-fail { background:#FEF2F2; border-color:#FECACA; }
    .check-top { display:flex; align-items:center; gap:8px; margin-bottom:6px; }
    .check-icon { font-size:14px; }
    .check-name { font-size:13px; font-weight:600; flex:1; }
    .check-ok .check-name   { color:#15803D; }
    .check-fail .check-name { color:#991B1B; }
    .check-ms { font-size:11px; color:var(--text-tertiary); }
    .check-msg { font-size:12px; margin-bottom:4px; }
    .check-ok .check-msg   { color:#15803D; }
    .check-fail .check-msg { color:#991B1B; }
    .check-endpoint { font-size:10px; color:var(--text-tertiary); font-family:monospace; word-break:break-all; }

    .ticker-result { background:var(--bg-primary); border:0.5px solid var(--border); border-radius:12px; padding:16px; margin-bottom:16px; }
    .tr-header { display:flex; align-items:center; gap:12px; margin-bottom:14px; }
    .tr-ticker { font-size:18px; font-weight:700; color:var(--text-primary); }
    .tr-status { font-size:12px; padding:3px 10px; border-radius:10px; font-weight:600; }
    .tr-status.ok   { background:#EAF3DE; color:#2E5C0E; }
    .tr-status.fail { background:#FEE2E2; color:#991B1B; }
    .tr-time { font-size:12px; color:var(--text-tertiary); margin-left:auto; }
    .tr-grid { display:grid; grid-template-columns:1fr 1fr; gap:10px; }
    .tr-item { padding:12px; border-radius:8px; border:0.5px solid; }
    .item-ok   { background:#F0FDF4; border-color:#BBF7D0; }
    .item-fail { background:#FEF2F2; border-color:#FECACA; }
    .tr-item-title { font-size:12px; font-weight:600; margin-bottom:6px; color:var(--text-primary); }
    .tr-item-data  { font-size:12px; color:#15803D; line-height:1.5; }
    .tr-item-error { font-size:12px; color:#991B1B; }

    .raw-result { background:var(--bg-secondary); border-radius:10px; padding:14px; margin-bottom:16px; }
    .rr-title { font-size:13px; font-weight:600; color:var(--text-primary); margin-bottom:8px; }
    .rr-json { font-size:11px; color:var(--text-secondary); overflow-x:auto; white-space:pre-wrap; margin:0; }

    .api-ref { background:var(--bg-primary); border:0.5px solid var(--border); border-radius:12px; padding:16px; }
    .ar-title { font-size:13px; font-weight:600; color:var(--text-primary); margin-bottom:12px; }
    .ar-table { display:flex; flex-direction:column; gap:0; }
    .ar-row { display:grid; grid-template-columns:auto 1fr 1fr auto; gap:12px; align-items:center; padding:8px 0; border-bottom:0.5px solid var(--border-light); font-size:12px; }
    .ar-row:last-child { border-bottom:none; }
    .ar-method { background:#EFF6FF; color:#1D4ED8; padding:2px 8px; border-radius:6px; font-size:10px; font-weight:700; }
    .ar-path   { font-family:monospace; color:var(--text-primary); }
    .ar-desc   { color:var(--text-secondary); }
    .ar-link   { color:#1D4ED8; text-decoration:none; white-space:nowrap; }
    .ar-link:hover { text-decoration:underline; }
  `]
})
export class DiagnosticsComponent implements OnInit {
  health: HealthResponse | null = null;
  tickerResult: TickerTestResponse | null = null;
  yahooResult: any = null;
  loadingHealth = false;
  loadingTicker = false;
  testTicker = 'HAL';

  apiBase = environment.apiUrl.replace('/api', '');

  apiEndpoints = [
    { path: '/api/diagnostics/health',       desc: 'Full health check — all external APIs' },
    { path: '/api/diagnostics/ping',         desc: 'Quick ping — app is alive' },
    { path: '/api/diagnostics/ticker/HAL',   desc: 'Test live ticker fetch (replace HAL)' },
    { path: '/api/diagnostics/foundry',      desc: 'Test Azure AI Foundry connection only' },
    { path: '/api/diagnostics/yahoo/HAL',    desc: 'Test Yahoo Finance URLs directly' },
    { path: '/api/research/universe',        desc: 'List default stock universe' },
    { path: '/health',                       desc: 'Simple app liveness check' },
    { path: '/swagger',                      desc: 'Swagger UI — all API endpoints' },
  ];

  constructor(private http: HttpClient) {}

  ngOnInit(): void {
    this.runFullHealth();
  }

  runFullHealth(): void {
    this.loadingHealth = true;
    this.http.get<HealthResponse>(`${environment.apiUrl}/diagnostics/health`)
      .subscribe({
        next:  r  => { this.health = r; this.loadingHealth = false; },
        error: e  => {
          this.loadingHealth = false;
          this.health = {
            healthy: false,
            timestamp: new Date().toISOString(),
            environment: 'Unknown',
            checks: { api_connection: { ok: false, message: e.message || 'API not reachable', elapsedMs: 0, endpoint: environment.apiUrl } }
          };
        }
      });
  }

  runTickerTest(): void {
    const t = this.testTicker.trim().toUpperCase();
    if (!t) return;
    this.loadingTicker = true;
    this.tickerResult = null;
    this.http.get<TickerTestResponse>(`${environment.apiUrl}/diagnostics/ticker/${t}`)
      .subscribe({
        next:  r  => { this.tickerResult = r; this.loadingTicker = false; },
        error: () => { this.loadingTicker = false; }
      });
  }

  runYahooTest(): void {
    const t = this.testTicker.trim().toUpperCase() || 'HAL';
    this.http.get<any>(`${environment.apiUrl}/diagnostics/yahoo/${t}`)
      .subscribe({
        next:  r  => { this.yahooResult = r; },
        error: e  => { this.yahooResult = { error: e.message }; }
      });
  }

  get checkEntries(): { key: string; result: CheckResult }[] {
    if (!this.health?.checks) return [];
    return Object.entries(this.health.checks)
      .map(([key, result]) => ({ key, result: result as CheckResult }));
  }

  formatCheckName(key: string): string {
    return key.replace(/_/g, ' ').replace(/\b\w/g, c => c.toUpperCase());
  }
}
