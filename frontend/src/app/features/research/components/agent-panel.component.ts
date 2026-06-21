import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { AgentResult } from '../../../core/models/models';

@Component({
  selector: 'app-agent-panel',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="agents-grid">
      <div class="agent-card" *ngFor="let agent of agents">
        <div class="ac-header">
          <div class="ac-icon" [style.background]="iconBg(agent.agentType)">
            <span>{{ iconEmoji(agent.agentType) }}</span>
          </div>
          <div class="ac-meta">
            <div class="ac-name">{{ friendlyName(agent.agentType) }}</div>
            <div class="ac-status">
              <span [class]="scoreClass(agent.score)">{{ agent.score }}/100</span>
              <span class="ac-time" *ngIf="agent.duration">{{ formatDuration(agent.duration) }}</span>
            </div>
          </div>
          <div class="ac-score-ring"
            [style.border-color]="scoreColor(agent.score)"
            [style.color]="scoreColor(agent.score)">
            {{ agent.score }}
          </div>
        </div>

        <div class="score-bar-track">
          <div class="score-bar-fill"
            [style.width.%]="agent.score"
            [style.background]="scoreColor(agent.score)">
          </div>
        </div>

        <p class="ac-summary">{{ agent.summary }}</p>

        <ul class="ac-bullets" *ngIf="agent.bullets?.length">
          <li *ngFor="let b of agent.bullets">{{ b }}</li>
        </ul>

        <div class="ac-error" *ngIf="!agent.isSuccessful">
          ⚠ Agent error — results may be incomplete
        </div>
      </div>
    </div>
  `,
  styles: [`
    .agents-grid { display:grid; grid-template-columns:1fr 1fr; gap:12px; }
    @media(max-width:900px) { .agents-grid { grid-template-columns:1fr; } }
    .agent-card { background:var(--bg-primary); border:0.5px solid var(--border); border-radius:12px; padding:16px; }
    .ac-header { display:flex; align-items:center; gap:10px; margin-bottom:10px; }
    .ac-icon { width:34px; height:34px; border-radius:9px; display:flex; align-items:center; justify-content:center; font-size:16px; flex-shrink:0; }
    .ac-meta { flex:1; }
    .ac-name { font-size:13px; font-weight:600; color:var(--text-primary); }
    .ac-status { display:flex; align-items:center; gap:8px; margin-top:2px; }
    .ac-time { font-size:11px; color:var(--text-tertiary); }
    .score-high { color:#16a34a; font-size:12px; font-weight:600; }
    .score-mid  { color:#ca8a04; font-size:12px; font-weight:600; }
    .score-low  { color:#dc2626; font-size:12px; font-weight:600; }
    .ac-score-ring { width:36px; height:36px; border-radius:50%; border:2.5px solid; display:flex; align-items:center; justify-content:center; font-size:11px; font-weight:700; flex-shrink:0; }
    .score-bar-track { height:4px; background:var(--bg-secondary); border-radius:2px; overflow:hidden; margin-bottom:10px; }
    .score-bar-fill  { height:100%; border-radius:2px; transition:width .4s ease; }
    .ac-summary { font-size:12px; color:var(--text-secondary); line-height:1.6; margin-bottom:10px; }
    .ac-bullets { list-style:none; padding:0; margin:0; }
    .ac-bullets li { font-size:12px; color:var(--text-secondary); padding:3px 0 3px 12px; position:relative; line-height:1.45; border-bottom:0.5px solid var(--border-light); }
    .ac-bullets li:last-child { border-bottom:none; }
    .ac-bullets li::before { content:"·"; position:absolute; left:2px; color:var(--text-tertiary); }
    .ac-error { font-size:11px; color:#dc2626; background:#FEF2F2; border:0.5px solid #FECACA; border-radius:6px; padding:6px 10px; margin-top:8px; }
  `]
})
export class AgentPanelComponent {
  @Input() agents: AgentResult[] = [];

  friendlyName(type: string): string {
    const map: Record<string, string> = {
      DataIngestion:   'Agent 1 — Data Ingestion',
      DataValidation:  'Agent 2 — Data Validation',
      Fundamental:     'Agent 3 — Fundamental',
      Valuation:       'Agent 4 — Valuation',
      Technical:       'Agent 5 — Technical',
      NewsSentiment:   'Agent 6 — News & Sentiment',
      Risk:            'Agent 7 — Risk',
      MacroSector:     'Agent 8 — Macro / Sector',
      CorporateActions:'Agent 9 — Corporate Actions',
      Memory:          'Agent 10 — Memory',
      BreakoutScanner: 'Agent 11 — Breakout Context',
      Critic:          'Agent 12 — Critic / Debate',
      Portfolio:       'Agent 13 — Portfolio'
    };
    return map[type] || type;
  }

  iconEmoji(type: string): string {
    const map: Record<string, string> = {
      DataIngestion:   '📡', DataValidation:  '✅',
      Fundamental:     '📊', Valuation:       '🧮',
      Technical:       '📈', NewsSentiment:   '📰',
      Risk:            '🛡', MacroSector:     '🌏',
      CorporateActions:'🏛', Memory:          '🧠',
      BreakoutScanner: '⚡', Critic:          '🔍',
      Portfolio:       '💼'
    };
    return map[type] || '🤖';
  }

  iconBg(type: string): string {
    const map: Record<string, string> = {
      DataIngestion:   '#F0F9FF', DataValidation:  '#F0FDF4',
      Fundamental:     '#EFF6FF', Valuation:       '#F0FDF4',
      Technical:       '#FFFBEB', NewsSentiment:   '#F5F3FF',
      Risk:            '#FEF2F2', MacroSector:     '#ECFDF5',
      CorporateActions:'#FFF7ED', Memory:          '#F0F9FF',
      BreakoutScanner: '#FEFCE8', Critic:          '#FAFAF9',
      Portfolio:       '#F0F9FF'
    };
    return map[type] || '#F8FAFC';
  }

  scoreColor(score: number): string {
    return score >= 70 ? '#16a34a' : score >= 50 ? '#ca8a04' : '#dc2626';
  }

  scoreClass(score: number): string {
    return score >= 70 ? 'score-high' : score >= 50 ? 'score-mid' : 'score-low';
  }

  formatDuration(duration: string): string {
    const m = (duration || '').match(/(\d+):(\d+):(\d+)\.?(\d*)/);
    if (!m) return '';
    const secs = parseInt(m[3]);
    const ms   = m[4] ? m[4].slice(0, 1) : '0';
    return `${secs}.${ms}s`;
  }
}
