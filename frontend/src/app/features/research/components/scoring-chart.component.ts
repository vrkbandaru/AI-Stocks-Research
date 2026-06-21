import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ScoringBreakdown } from '../../../core/models/models';

@Component({
  selector: 'app-scoring-chart',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="scoring-section" *ngIf="scoring">
      <div class="sc-row" *ngFor="let item of scoreItems">
        <div class="sc-label">
          <span class="sc-emoji">{{ item.emoji }}</span>
          <span class="sc-name">{{ item.label }}</span>
          <span class="sc-weight">({{ item.weight }}%)</span>
        </div>
        <div class="sc-track">
          <div class="sc-fill" [style.width.%]="item.value" [style.background]="colorForScore(item.value)"></div>
        </div>
        <div class="sc-val" [style.color]="colorForScore(item.value)">{{ item.value }}</div>
      </div>
      <div class="sc-total-row">
        <span class="sc-total-label">Weighted Total</span>
        <div class="sc-total-bar-track">
          <div class="sc-total-bar" [style.width.%]="scoring.weightedTotal"></div>
        </div>
        <span class="sc-total-val">{{ scoring.weightedTotal | number:'1.1-1' }}</span>
      </div>
    </div>
  `,
  styles: [`
    .scoring-section { display: flex; flex-direction: column; gap: 8px; }
    .sc-row { display: flex; align-items: center; gap: 10px; }
    .sc-label { display: flex; align-items: center; gap: 6px; width: 200px; flex-shrink: 0; }
    .sc-emoji { font-size: 14px; width: 18px; }
    .sc-name { font-size: 13px; color: var(--text-primary); }
    .sc-weight { font-size: 11px; color: var(--text-tertiary); }
    .sc-track { flex: 1; height: 8px; background: var(--bg-secondary); border-radius: 4px; overflow: hidden; }
    .sc-fill { height: 100%; border-radius: 4px; transition: width 0.4s ease; }
    .sc-val { font-size: 13px; font-weight: 600; min-width: 30px; text-align: right; }

    .sc-total-row {
      display: flex; align-items: center; gap: 10px;
      padding-top: 10px;
      border-top: 0.5px solid var(--border);
      margin-top: 4px;
    }
    .sc-total-label { font-size: 13px; font-weight: 600; color: var(--text-primary); width: 200px; flex-shrink: 0; }
    .sc-total-bar-track { flex: 1; height: 10px; background: var(--bg-secondary); border-radius: 5px; overflow: hidden; }
    .sc-total-bar { height: 100%; background: linear-gradient(90deg, #1D4ED8, #60A5FA); border-radius: 5px; transition: width 0.5s ease; }
    .sc-total-val { font-size: 15px; font-weight: 700; color: #1D4ED8; min-width: 40px; text-align: right; }
  `]
})
export class ScoringChartComponent {
  @Input() scoring!: ScoringBreakdown;

  get scoreItems() {
    if (!this.scoring) return [];
    return [
      { label: 'Fundamentals', emoji: '📊', value: this.scoring.fundamentalScore, weight: 30 },
      { label: 'Risk (inverted)', emoji: '🛡', value: 100 - this.scoring.riskScore, weight: 20 },
      { label: 'Valuation', emoji: '🧮', value: this.scoring.valuationScore, weight: 20 },
      { label: 'Technicals', emoji: '📈', value: this.scoring.technicalScore, weight: 10 },
      { label: 'News & Sentiment', emoji: '📰', value: this.scoring.newsSentimentScore, weight: 10 },
      { label: 'Macro / Sector', emoji: '🌏', value: this.scoring.macroSectorScore, weight: 5 },
      { label: 'Breakout Timing', emoji: '⚡', value: this.scoring.breakoutScore, weight: 5 },
    ];
  }

  colorForScore(v: number): string {
    if (v >= 70) return '#16a34a';
    if (v >= 50) return '#ca8a04';
    return '#dc2626';
  }
}
