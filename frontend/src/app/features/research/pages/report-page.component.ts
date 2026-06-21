import { Component, OnInit, OnDestroy } from '@angular/core';
import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { Subject, takeUntil } from 'rxjs';
import { ResearchService } from '../../../core/services/research.service';
import { SignalRService } from '../../../core/services/signalr.service';
import { WatchlistService } from '../../../core/services/watchlist.service';
import { NewsItem, PipelineStatus, StockReport } from '../../../core/models/models';
import { PipelineProgressComponent } from '../components/pipeline-progress.component';
import { AgentPanelComponent } from '../components/agent-panel.component';
import { ScoringChartComponent } from '../components/scoring-chart.component';

type Tab = 'overview' | 'agents' | 'scoring' | 'news' | 'pipeline';

@Component({
  selector: 'app-report-page',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink,
    PipelineProgressComponent, AgentPanelComponent, ScoringChartComponent],
  template: `
    <!-- Sticky header -->
    <div class="page-header">
      <div class="ph-left">
        <a routerLink="/research" class="back-link">← Research</a>
        <h1 class="ph-ticker">{{ ticker }}</h1>
        <span class="ph-sub" *ngIf="report">{{ report.stockName }} · {{ report.exchange }}</span>
      </div>
      <div class="ph-right">
        <div class="analyze-bar">
          <input type="text" class="analyze-input"
            [(ngModel)]="newTicker" (keyup.enter)="analyzeNew()"
            placeholder="Analyze another stock…" autocomplete="off" />
          <button class="analyze-run-btn"
            [disabled]="!newTicker.trim() || analyzing" (click)="analyzeNew()">
            {{ analyzing ? 'Running…' : 'Run' }}
          </button>
        </div>
      </div>
    </div>

    <div class="page-body">

      <!-- Pipeline live progress -->
      <app-pipeline-progress
        *ngIf="pipelineStatus && !report?.isComplete"
        [status]="pipelineStatus">
      </app-pipeline-progress>

      <!-- Analyzing skeleton -->
      <div class="analyzing-state" *ngIf="analyzing && !pipelineStatus">
        <div class="as-spinner"></div>
        <div class="as-text">
          Starting 13-agent pipeline for <strong>{{ ticker }}</strong>…
          <span class="as-note">Fetching live data from NSE / BSE</span>
        </div>
      </div>

      <!-- Error state -->
      <div class="error-state" *ngIf="error && !analyzing">
        <div class="es-icon">⚠</div>
        <div class="es-msg">{{ error }}</div>
        <button class="btn-retry" (click)="runAnalysis()">Retry Analysis</button>
      </div>

      <!-- Full report -->
      <div class="report" *ngIf="report?.isComplete">

        <!-- Verdict cards -->
        <div class="verdict-grid">
          <div class="verdict-card featured">
            <div class="vc-label">Final Verdict</div>
            <div class="vc-value" [class]="recClass(report!.recommendation)">
              {{ report!.recommendation }}
            </div>
            <div class="vc-sub">{{ report!.confidence }} · {{ report!.confidencePercent | number:'1.0-0' }}% confidence</div>
          </div>

          <div class="verdict-card">
            <div class="vc-label">1-Year Potential</div>
            <div class="vc-value">{{ formatUpside(report!.upsideMin, report!.upsideMax) }}</div>
            <div class="vc-sub">vs NSE benchmark</div>
          </div>

          <div class="verdict-card">
            <div class="vc-label">Risk Score</div>
            <div class="vc-value" [style.color]="riskColor(report!.riskScore)">
              {{ report!.riskScore | number:'1.1-1' }} / 10
            </div>
            <div class="vc-sub">Lower is safer</div>
          </div>

          <div class="verdict-card">
            <div class="vc-label">Allocation</div>
            <div class="vc-value">{{ report!.allocationPercent | number:'1.0-1' }}%</div>
            <div class="vc-sub">of portfolio</div>
          </div>

          <div class="verdict-card">
            <div class="vc-label">Weighted Score</div>
            <div class="vc-value">{{ report!.scoring?.weightedTotal | number:'1.1-1' }}</div>
            <div class="vc-sub">/ 100 composite</div>
          </div>

          <!-- Issue 1 fix: price card with timestamp and source -->
          <div class="verdict-card price-card">
            <div class="vc-label">Current Price</div>
            <div class="vc-value">₹{{ report!.price | number:'1.0-2' }}</div>
            <div class="vc-sub" [class]="report!.priceChangePercent >= 0 ? 'pos' : 'neg'">
              {{ report!.priceChangePercent >= 0 ? '+' : '' }}{{ report!.priceChangePercent | number:'1.1-1' }}% today
            </div>
            <!-- Fix 1: timestamp of price -->
            <div class="price-meta">
              <span class="price-time">
                🕐 {{ report!.priceLastUpdated | date:'dd-MMM-yyyy HH:mm' }} IST
              </span>
              <span class="price-src">{{ report!.priceSource }}</span>
            </div>
          </div>
        </div>

        <!-- Tabs -->
        <div class="tabs">
          <button class="tab" [class.active]="activeTab==='overview'"  (click)="activeTab='overview'">Overview</button>
          <button class="tab" [class.active]="activeTab==='agents'"    (click)="activeTab='agents'">Agent Reports ({{ report!.agentResults.length }})</button>
          <button class="tab" [class.active]="activeTab==='scoring'"   (click)="activeTab='scoring'">Scoring</button>
          <button class="tab" [class.active]="activeTab==='news'"      (click)="loadNews()">News & Events</button>
          <button class="tab" [class.active]="activeTab==='pipeline'"  (click)="activeTab='pipeline'">Pipeline</button>
        </div>

        <!-- Overview tab -->
        <div *ngIf="activeTab==='overview'" class="tab-body">

          <!-- Agent 13 widget: live breakout/breakdown context for this stock -->
          <div class="breakout-widget" *ngIf="breakoutResult"
            [class.bw-bull]="breakoutResult.score > 55"
            [class.bw-bear]="breakoutResult.score < 45"
            [class.bw-neutral]="breakoutResult.score >= 45 && breakoutResult.score <= 55">
            <div class="bw-header">
              <span class="bw-icon">{{ breakoutResult.score > 55 ? '🟢' : breakoutResult.score < 45 ? '🔴' : '⚪' }}</span>
              <span class="bw-title">
                {{ breakoutResult.score > 55 ? 'Live Bullish Breakout' :
                   breakoutResult.score < 45 ? 'Live Bearish Breakdown' :
                   'No Active Breakout Right Now' }}
              </span>
              <a routerLink="/breakouts" class="bw-link">Full scanner →</a>
            </div>
            <p class="bw-summary">{{ breakoutResult.summary }}</p>
            <ul class="bw-bullets" *ngIf="breakoutResult.bullets?.length">
              <li *ngFor="let b of breakoutResult.bullets">{{ b }}</li>
            </ul>
            <div class="bw-caveat">
              ⚠ Technical pattern signal only — not a guarantee. Used as a small timing
              overlay ({{ '5%' }} weight) on top of the fundamental/valuation thesis above.
            </div>
          </div>

          <div class="cases-grid">
            <div class="case-card bull">
              <div class="case-title">🟢 Bull Case</div>
              <ul class="case-list">
                <li *ngFor="let c of report!.bullCases">{{ c }}</li>
              </ul>
            </div>
            <div class="case-card bear">
              <div class="case-title">🔴 Bear Case</div>
              <ul class="case-list">
                <li *ngFor="let c of report!.bearCases">{{ c }}</li>
              </ul>
            </div>
          </div>

          <div class="section-block">
            <div class="sb-title">⚡ Thesis Invalidation Triggers</div>
            <div class="trigger-list">
              <div class="trigger-item" *ngFor="let t of report!.invalidationTriggers">
                <span class="ti-icon">⚠</span>{{ t }}
              </div>
            </div>
          </div>

          <div class="section-block">
            <div class="sb-title">🧠 Final Reasoning</div>
            <div class="reasoning-box">{{ report!.finalReasoning }}</div>
          </div>

          <div class="section-block">
            <div class="sb-title">💼 Portfolio Allocation</div>
            <div class="alloc-row">
              <div class="alloc-track">
                <div class="alloc-fill" [style.width.%]="report!.allocationPercent * 10"></div>
              </div>
              <span class="alloc-label">{{ report!.allocationPercent | number:'1.0-1' }}% of portfolio</span>
            </div>
            <div class="alloc-hint">
              Based on confidence ({{ report!.confidence }}) and risk score ({{ report!.riskScore | number:'1.1-1' }}/10)
            </div>
          </div>
        </div>

        <!-- Agents tab -->
        <div *ngIf="activeTab==='agents'" class="tab-body">
          <app-agent-panel [agents]="report!.agentResults"></app-agent-panel>
          <div class="critic-box" *ngIf="criticResult">
            <div class="cb-title">🔍 Debate / Critic Agent Review</div>
            <p class="cb-text">{{ criticResult.summary }}</p>
          </div>
        </div>

        <!-- Scoring tab -->
        <div *ngIf="activeTab==='scoring'" class="tab-body">
          <div class="scoring-explainer">
            6 specialist agents contribute weighted scores. Fundamentals (30%) and Risk (20%)
            carry the most weight for a 1-year horizon. Technicals are intentionally lower (15%)
            as they serve timing, not thesis.
          </div>
          <app-scoring-chart [scoring]="report!.scoring"></app-scoring-chart>
          <div class="weight-table">
            <div class="wt-row header">
              <span>Dimension</span><span>Weight</span><span>Score</span><span>Contribution</span>
            </div>
            <div class="wt-row" *ngFor="let row of weightRows">
              <span>{{ row.label }}</span>
              <span>{{ row.weight }}%</span>
              <span [style.color]="scoreColor(row.raw)">{{ row.raw }}</span>
              <span>{{ (row.raw * row.weight / 100) | number:'1.1-1' }}</span>
            </div>
            <div class="wt-row total">
              <span>Total</span><span>100%</span><span>—</span>
              <span class="wt-total-val">{{ report!.scoring?.weightedTotal | number:'1.1-1' }}</span>
            </div>
          </div>
        </div>

        <!-- News tab -->
        <div *ngIf="activeTab==='news'" class="tab-body">
          <div class="news-loading" *ngIf="newsLoading">Loading live news…</div>
          <div class="news-list" *ngIf="!newsLoading">
            <div class="news-item" *ngFor="let n of news">
              <div class="ni-dot" [style.background]="sentimentColor(n.sentiment)"></div>
              <div class="ni-body">
                <div class="ni-headline">
                  {{ n.headline }}
                  <span class="sentiment-pill" [class]="sentimentClass(n.sentiment)">{{ n.sentiment }}</span>
                </div>
                <div class="ni-meta">{{ n.source }} · {{ timeAgo(n.publishedAt) }}</div>
                <div class="ni-summary" *ngIf="n.summary && n.summary !== n.headline">{{ n.summary }}</div>
              </div>
            </div>
            <div class="no-news" *ngIf="!news.length">
              No recent news found for {{ ticker }} on Yahoo Finance.
            </div>
          </div>
        </div>

        <!-- Pipeline tab -->
        <div *ngIf="activeTab==='pipeline'" class="tab-body">
          <div class="pipe-header">All 13 agents — pipeline execution</div>
          <div class="pipe-stages">
            <div class="pipe-step" *ngFor="let step of pipelineSteps; let i = index">
              <div class="pipe-dot">{{ i + 1 }}</div>
              <div class="pipe-content">
                <div class="pipe-name">{{ step.name }}</div>
                <div class="pipe-desc">{{ step.desc }}</div>
              </div>
            </div>
          </div>

          <div class="section-block" style="margin-top:16px">
            <div class="sb-title">Execution Summary</div>
            <div class="exec-table">
              <div class="et-row header">
                <span>Agent</span><span>Status</span><span>Score</span><span>Duration</span>
              </div>
              <div class="et-row" *ngFor="let a of report!.agentResults">
                <span>{{ friendlyAgentName(a.agentType) }}</span>
                <span [class]="a.isSuccessful ? 'status-ok' : 'status-err'">
                  {{ a.isSuccessful ? '✓ OK' : '✕ Error' }}
                </span>
                <span [style.color]="scoreColor(a.score)">{{ a.score }}</span>
                <span class="exec-time">{{ formatDuration(a.duration) }}</span>
              </div>
            </div>
          </div>

          <div class="section-block">
            <div class="sb-title">Report Metadata</div>
            <div class="meta-grid">
              <div class="meta-item">
                <span class="meta-label">Report ID</span>
                <span class="meta-val">{{ report!.id }}</span>
              </div>
              <div class="meta-item">
                <span class="meta-label">Generated</span>
                <span class="meta-val">{{ report!.generatedAt | date:'medium' }}</span>
              </div>
              <div class="meta-item">
                <span class="meta-label">Agents Run</span>
                <span class="meta-val">{{ report!.agentResults.length }} / 13</span>
              </div>
              <div class="meta-item">
                <span class="meta-label">Data Source</span>
                <span class="meta-val">{{ report!.priceSource }}</span>
              </div>
            </div>
          </div>
        </div>

      </div>
    </div>
  `,
  styles: [`
    .page-header { display:flex; align-items:center; justify-content:space-between; padding:14px 24px; background:var(--bg-primary); border-bottom:0.5px solid var(--border); position:sticky; top:48px; z-index:90; }
    .ph-left { display:flex; align-items:center; gap:12px; }
    .back-link { font-size:13px; color:var(--text-secondary); text-decoration:none; }
    .back-link:hover { color:var(--text-primary); }
    .ph-ticker { font-size:20px; font-weight:700; color:var(--text-primary); margin:0; }
    .ph-sub { font-size:13px; color:var(--text-secondary); }
    .analyze-bar { display:flex; gap:8px; }
    .analyze-input { padding:8px 14px; border:0.5px solid var(--border); border-radius:8px; background:var(--bg-secondary); color:var(--text-primary); font-size:13px; outline:none; width:220px; text-transform:uppercase; }
    .analyze-input::placeholder { text-transform:none; color:var(--text-tertiary); }
    .analyze-input:focus { border-color:#1D4ED8; }
    .analyze-run-btn { padding:8px 18px; background:#1D4ED8; color:#fff; border:none; border-radius:8px; font-size:13px; font-weight:500; cursor:pointer; }
    .analyze-run-btn:disabled { opacity:.5; cursor:not-allowed; }
    .page-body { padding:20px 24px; }

    /* States */
    .analyzing-state { display:flex; align-items:center; gap:14px; padding:32px; background:var(--bg-primary); border:0.5px solid var(--border); border-radius:12px; margin-bottom:20px; }
    .as-spinner { width:28px; height:28px; border:3px solid var(--bg-secondary); border-top-color:#1D4ED8; border-radius:50%; animation:spin .8s linear infinite; flex-shrink:0; }
    @keyframes spin { to { transform:rotate(360deg); } }
    .as-text { font-size:14px; color:var(--text-secondary); display:flex; flex-direction:column; gap:4px; }
    .as-note { font-size:12px; color:var(--text-tertiary); }
    .error-state { display:flex; flex-direction:column; align-items:center; gap:12px; padding:40px; background:#FEF2F2; border:0.5px solid #FECACA; border-radius:12px; }
    .es-icon { font-size:28px; }
    .es-msg { font-size:14px; color:#991B1B; text-align:center; max-width:500px; }
    .btn-retry { padding:8px 20px; background:#DC2626; color:#fff; border:none; border-radius:8px; cursor:pointer; font-size:13px; }

    /* Verdict grid */
    .verdict-grid { display:grid; grid-template-columns:repeat(3,1fr); gap:10px; margin-bottom:20px; }
    .verdict-card { background:var(--bg-primary); border:0.5px solid var(--border); border-radius:12px; padding:16px; }
    .verdict-card.featured { border:1.5px solid #1D4ED8; background:#EFF6FF; }
    .vc-label { font-size:10px; color:var(--text-tertiary); font-weight:600; text-transform:uppercase; letter-spacing:.06em; margin-bottom:6px; }
    .vc-value { font-size:22px; font-weight:700; color:var(--text-primary); margin-bottom:3px; }
    .vc-sub { font-size:12px; color:var(--text-secondary); }
    .rec-buy  { color:#16a34a !important; }
    .rec-hold { color:#ca8a04 !important; }
    .rec-sell { color:#dc2626 !important; }
    .pos { color:#16a34a; } .neg { color:#dc2626; }

    /* Issue 1 fix: price meta block */
    .price-meta { margin-top:6px; display:flex; flex-direction:column; gap:2px; }
    .price-time { font-size:10px; color:var(--text-tertiary); }
    .price-src  { font-size:10px; color:#1D4ED8; font-weight:500; }

    /* Tabs */
    .tabs { display:flex; gap:2px; border-bottom:0.5px solid var(--border); margin-bottom:20px; }
    .tab { padding:9px 16px; font-size:13px; color:var(--text-secondary); background:none; border:none; cursor:pointer; border-bottom:2px solid transparent; margin-bottom:-1px; }
    .tab:hover { color:var(--text-primary); }
    .tab.active { color:var(--text-primary); border-bottom-color:#1D4ED8; font-weight:500; }
    .tab-body { animation:fadeIn .15s ease; }
    @keyframes fadeIn { from{opacity:0;transform:translateY(6px)} to{opacity:1;transform:none} }

    /* Cases */
    /* Agent 13 widget — breakout context */
    .breakout-widget { border-radius: 12px; padding: 16px; margin-bottom: 16px; border: 0.5px solid; }
    .breakout-widget.bw-bull    { background: #F0FDF4; border-color: #BBF7D0; }
    .breakout-widget.bw-bear    { background: #FEF2F2; border-color: #FECACA; }
    .breakout-widget.bw-neutral { background: var(--bg-secondary); border-color: var(--border); }
    .bw-header { display: flex; align-items: center; gap: 8px; margin-bottom: 8px; }
    .bw-icon { font-size: 15px; }
    .bw-title { font-size: 13px; font-weight: 600; color: var(--text-primary); flex: 1; }
    .bw-link { font-size: 11.5px; color: #1D4ED8; text-decoration: none; white-space: nowrap; }
    .bw-link:hover { text-decoration: underline; }
    .bw-summary { font-size: 12.5px; color: var(--text-secondary); line-height: 1.55; margin-bottom: 8px; }
    .bw-bullets { list-style: none; padding: 0; margin: 0 0 10px; }
    .bw-bullets li { font-size: 12px; color: var(--text-secondary); padding: 3px 0 3px 12px; position: relative; line-height: 1.45; }
    .bw-bullets li::before { content: "·"; position: absolute; left: 2px; color: var(--text-tertiary); }
    .bw-caveat { font-size: 11px; color: var(--text-tertiary); line-height: 1.5; border-top: 0.5px solid rgba(0,0,0,0.06); padding-top: 8px; }

    .cases-grid { display:grid; grid-template-columns:1fr 1fr; gap:12px; margin-bottom:16px; }
    .case-card { border-radius:12px; padding:16px; }
    .case-card.bull { background:#F0FDF4; border:0.5px solid #BBF7D0; }
    .case-card.bear { background:#FEF2F2; border:0.5px solid #FECACA; }
    .case-title { font-size:13px; font-weight:600; margin-bottom:10px; }
    .case-card.bull .case-title { color:#15803D; }
    .case-card.bear .case-title { color:#991B1B; }
    .case-list { list-style:none; padding:0; margin:0; }
    .case-list li { font-size:12px; padding:4px 0 4px 14px; position:relative; line-height:1.5; }
    .case-card.bull .case-list li { color:#15803D; }
    .case-card.bear .case-list li { color:#991B1B; }
    .case-list li::before { content:"•"; position:absolute; left:0; }

    /* Section blocks */
    .section-block { background:var(--bg-primary); border:0.5px solid var(--border); border-radius:12px; padding:16px; margin-bottom:14px; }
    .sb-title { font-size:13px; font-weight:600; color:var(--text-primary); margin-bottom:12px; }
    .trigger-list { display:flex; flex-direction:column; gap:6px; }
    .trigger-item { display:flex; align-items:flex-start; gap:8px; font-size:13px; color:var(--text-secondary); line-height:1.5; }
    .ti-icon { color:#F59E0B; flex-shrink:0; }
    .reasoning-box { font-size:13px; color:var(--text-secondary); line-height:1.7; }
    .alloc-row { display:flex; align-items:center; gap:12px; margin-bottom:6px; }
    .alloc-track { flex:1; height:10px; background:var(--bg-secondary); border-radius:5px; overflow:hidden; }
    .alloc-fill { height:100%; background:#1D4ED8; border-radius:5px; }
    .alloc-label { font-size:14px; font-weight:600; color:#1D4ED8; min-width:120px; }
    .alloc-hint { font-size:12px; color:var(--text-tertiary); }

    /* Critic */
    .critic-box { background:#FFFBEB; border:0.5px solid #FEF3C7; border-radius:12px; padding:16px; margin-top:14px; }
    .cb-title { font-size:13px; font-weight:600; color:#92400E; margin-bottom:8px; }
    .cb-text { font-size:13px; color:#92400E; line-height:1.65; }

    /* Scoring */
    .scoring-explainer { font-size:13px; color:var(--text-secondary); line-height:1.6; background:var(--bg-secondary); border-radius:8px; padding:12px 14px; margin-bottom:16px; }
    .weight-table { margin-top:16px; border:0.5px solid var(--border); border-radius:10px; overflow:hidden; }
    .wt-row { display:grid; grid-template-columns:1fr auto auto auto; gap:16px; padding:10px 14px; border-bottom:0.5px solid var(--border-light); font-size:13px; align-items:center; }
    .wt-row:last-child { border-bottom:none; }
    .wt-row.header { font-size:11px; font-weight:600; color:var(--text-tertiary); text-transform:uppercase; background:var(--bg-secondary); }
    .wt-row.total { font-weight:600; background:var(--bg-secondary); }
    .wt-total-val { font-size:15px; font-weight:700; color:#1D4ED8; }

    /* News */
    .news-loading { font-size:13px; color:var(--text-secondary); padding:20px 0; }
    .news-list { display:flex; flex-direction:column; }
    .news-item { display:flex; gap:12px; padding:14px 0; border-bottom:0.5px solid var(--border-light); }
    .news-item:last-child { border-bottom:none; }
    .ni-dot { width:8px; height:8px; border-radius:50%; margin-top:6px; flex-shrink:0; }
    .ni-body { flex:1; }
    .ni-headline { font-size:13px; color:var(--text-primary); line-height:1.5; margin-bottom:4px; display:flex; align-items:center; gap:8px; flex-wrap:wrap; }
    .ni-meta { font-size:11px; color:var(--text-tertiary); margin-bottom:4px; }
    .ni-summary { font-size:12px; color:var(--text-secondary); line-height:1.5; }
    .sentiment-pill { font-size:10px; padding:2px 8px; border-radius:10px; font-weight:600; }
    .pill-positive { background:#EAF3DE; color:#2E5C0E; }
    .pill-negative { background:#FEE2E2; color:#991B1B; }
    .pill-neutral  { background:var(--bg-secondary); color:var(--text-secondary); }
    .no-news { font-size:13px; color:var(--text-secondary); padding:24px 0; text-align:center; }

    /* Pipeline */
    .pipe-header { font-size:14px; font-weight:600; color:var(--text-primary); margin-bottom:14px; }
    .pipe-stages { display:flex; flex-direction:column; gap:0; margin-bottom:20px; }
    .pipe-step { display:flex; gap:14px; padding:10px 0; border-bottom:0.5px solid var(--border-light); }
    .pipe-step:last-child { border-bottom:none; }
    .pipe-dot { width:26px; height:26px; border-radius:50%; background:#EAF3DE; border:0.5px solid #BBD99B; color:#2E5C0E; font-size:11px; font-weight:700; display:flex; align-items:center; justify-content:center; flex-shrink:0; margin-top:2px; }
    .pipe-name { font-size:13px; font-weight:500; color:var(--text-primary); margin-bottom:2px; }
    .pipe-desc { font-size:12px; color:var(--text-secondary); line-height:1.45; }
    .exec-table { border:0.5px solid var(--border); border-radius:10px; overflow:hidden; }
    .et-row { display:grid; grid-template-columns:1fr auto auto auto; gap:16px; padding:9px 14px; border-bottom:0.5px solid var(--border-light); font-size:13px; align-items:center; }
    .et-row:last-child { border-bottom:none; }
    .et-row.header { font-size:11px; font-weight:600; text-transform:uppercase; color:var(--text-tertiary); background:var(--bg-secondary); }
    .status-ok { color:#16a34a; font-size:12px; }
    .status-err { color:#dc2626; font-size:12px; }
    .exec-time { color:var(--text-tertiary); font-size:12px; }
    .meta-grid { display:grid; grid-template-columns:1fr 1fr; gap:10px; }
    .meta-item { display:flex; flex-direction:column; gap:2px; }
    .meta-label { font-size:11px; color:var(--text-tertiary); text-transform:uppercase; letter-spacing:.05em; }
    .meta-val { font-size:13px; color:var(--text-primary); word-break:break-all; }
  `]
})
export class ReportPageComponent implements OnInit, OnDestroy {
  ticker = '';
  newTicker = '';
  report: StockReport | null = null;
  pipelineStatus: PipelineStatus | null = null;
  news: NewsItem[] = [];
  analyzing = false;
  newsLoading = false;
  error = '';
  activeTab: Tab = 'overview';
  private destroy$ = new Subject<void>();

  pipelineSteps = [
    { name: 'Agent 1 — Data Ingestion',     desc: 'Fetches live price, financials, filings and news from Yahoo Finance NSE/BSE feeds.' },
    { name: 'Agent 2 — Data Validation',    desc: 'Checks data freshness, completeness and consistency. Blocks analysis on critical failure.' },
    { name: 'Agent 3 — Fundamental',        desc: 'Analyses revenue growth, margins, ROCE, cash flow and order book quality.' },
    { name: 'Agent 4 — Valuation',          desc: 'Estimates fair value via DCF and relative multiples (P/E, P/B) vs sector peers.' },
    { name: 'Agent 5 — Technical',          desc: 'Computes RSI, MACD, SMA50/200 from live OHLCV data. Identifies trend and momentum.' },
    { name: 'Agent 6 — News & Sentiment',   desc: 'Analyses latest news headlines with keyword sentiment classifier.' },
    { name: 'Agent 7 — Risk',               desc: 'Scores leverage, liquidity, downside exposure and event risk.' },
    { name: 'Agent 8 — Macro / Sector',     desc: 'Adds India-specific policy context, capex cycle and sector tailwinds.' },
    { name: 'Agent 9 — Corporate Actions',  desc: 'Tracks dividends, splits, bonuses and pledge data from exchange filings.' },
    { name: 'Agent 10 — Memory',            desc: 'Compares current thesis against prior reports to detect drift or rating changes.' },
    { name: 'Agent 11 — Breakout Context',  desc: 'Checks if this stock is at a live breakout/breakdown level right now — a timing overlay on the thesis.' },
    { name: 'Agent 12 — Critic / Debate',   desc: 'Challenges assumptions from all agents. Adjusts confidence on weak signals.' },
    { name: 'Agent 13 — Portfolio',         desc: 'Produces final Buy/Hold/Sell, 1-year range, risk score and portfolio allocation.' },
  ];

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private researchService: ResearchService,
    private signalR: SignalRService,
    private watchlistService: WatchlistService
  ) {}

  ngOnInit(): void {
    this.route.params.pipe(takeUntil(this.destroy$)).subscribe(params => {
      this.ticker     = (params['ticker'] || '').toUpperCase();
      this.report     = null;
      this.error      = '';
      this.news       = [];
      this.activeTab  = 'overview';
      this.pipelineStatus = null;
      this.tryLoadCachedOrRun();
    });

    this.signalR.pipelineUpdates$.pipe(takeUntil(this.destroy$)).subscribe(status => {
      if (status.ticker === this.ticker) this.pipelineStatus = status;
    });

    this.signalR.reportCompletes$.pipe(takeUntil(this.destroy$)).subscribe(report => {
      if (report.ticker === this.ticker) {
        this.report     = report;
        this.analyzing  = false;
        this.pipelineStatus = null;
        // Fix 2: notify sidebar to refresh watchlist badges
        this.watchlistService.notifyRefresh();
      }
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  tryLoadCachedOrRun(): void {
    this.researchService.getLatestReport(this.ticker).subscribe({
      next: report => {
        this.report    = report;
        this.analyzing = false;
        // Fix 2: also refresh on cached load
        this.watchlistService.notifyRefresh();
      },
      error: () => this.runAnalysis()
    });
  }

  runAnalysis(): void {
    this.analyzing = true;
    this.error     = '';
    this.report    = null;

    this.researchService.analyzeStock(this.ticker).subscribe({
      next: report => {
        this.report    = report;
        this.analyzing = false;
        this.pipelineStatus = null;
        // Fix 2: refresh watchlist after analysis completes
        this.watchlistService.notifyRefresh();
      },
      error: err => {
        this.analyzing = false;
        this.error     = err.message || `Analysis failed for ${this.ticker}. ` +
                         'Ensure the ticker is valid on NSE/BSE and the API is running.';
      }
    });
  }

  analyzeNew(): void {
    const t = this.newTicker.trim().toUpperCase();
    if (!t) return;
    this.newTicker = '';
    this.router.navigate(['/research', t]);
  }

  loadNews(): void {
    this.activeTab = 'news';
    if (this.news.length) return;
    this.newsLoading = true;
    this.researchService.getNews(this.ticker).subscribe({
      next: items  => { this.news = items; this.newsLoading = false; },
      error: ()    => { this.newsLoading = false; }
    });
  }

  get criticResult() {
    return this.report?.agentResults.find(a => a.agentType === 'Critic');
  }

  get breakoutResult() {
    return this.report?.agentResults.find(a => a.agentType === 'BreakoutScanner');
  }

  get weightRows() {
    if (!this.report?.scoring) return [];
    const s = this.report.scoring;
    return [
      { label: 'Fundamentals',    weight: 30, raw: s.fundamentalScore },
      { label: 'Risk (inverted)', weight: 20, raw: 100 - s.riskScore },
      { label: 'Valuation',       weight: 20, raw: s.valuationScore },
      { label: 'Technicals',      weight: 10, raw: s.technicalScore },
      { label: 'News & Sentiment',weight: 10, raw: s.newsSentimentScore },
      { label: 'Macro / Sector',  weight: 5,  raw: s.macroSectorScore },
      { label: 'Breakout Timing', weight: 5,  raw: s.breakoutScore },
    ];
  }

  recClass(rec: string)  { return 'vc-value rec-' + (rec || '').toLowerCase(); }
  formatUpside(min: number, max: number) {
    const s = (n: number) => n >= 0 ? '+' : '';
    return `${s(min)}${min}% to ${s(max)}${max}%`;
  }
  riskColor(s: number)   { return s <= 4 ? '#16a34a' : s <= 6 ? '#ca8a04' : '#dc2626'; }
  scoreColor(v: number)  { return v >= 70 ? '#16a34a' : v >= 50 ? '#ca8a04' : '#dc2626'; }
  sentimentColor(s: string) { return s==='Positive' ? '#16a34a' : s==='Negative' ? '#dc2626' : '#94a3b8'; }
  sentimentClass(s: string) {
    return 'sentiment-pill ' + (s==='Positive' ? 'pill-positive' : s==='Negative' ? 'pill-negative' : 'pill-neutral');
  }
  timeAgo(dateStr: string) {
    const diff = Date.now() - new Date(dateStr).getTime();
    const h = Math.floor(diff / 3600000);
    const d = Math.floor(h / 24);
    if (d > 0) return `${d}d ago`;
    if (h > 0) return `${h}h ago`;
    return 'just now';
  }
  formatDuration(duration: string) {
    const m = (duration || '').match(/(\d+):(\d+):(\d+)\.?(\d*)/);
    if (!m) return '—';
    return `${parseInt(m[3])}.${(m[4] || '0').slice(0,1)}s`;
  }
  friendlyAgentName(type: string) {
    const map: Record<string,string> = {
      DataIngestion:'1. Data Ingestion', DataValidation:'2. Data Validation',
      Fundamental:'3. Fundamental', Valuation:'4. Valuation', Technical:'5. Technical',
      NewsSentiment:'6. News & Sentiment', Risk:'7. Risk', MacroSector:'8. Macro/Sector',
      CorporateActions:'9. Corp. Actions', Memory:'10. Memory',
      BreakoutScanner:'11. Breakout Context', Critic:'12. Critic', Portfolio:'13. Portfolio'
    };
    return map[type] || type;
  }
}
