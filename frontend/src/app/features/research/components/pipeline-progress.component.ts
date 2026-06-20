import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { PipelineStatus } from '../../../core/models/models';

@Component({
  selector: 'app-pipeline-progress',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="pipeline-card" *ngIf="status">
      <div class="pc-header">
        <div class="pc-title">
          <span class="pc-dot pulse"></span>
          Analysis in progress — {{ status.ticker }}
        </div>
        <span class="pc-pct">{{ status.progressPercent }}%</span>
      </div>

      <!-- Progress bar -->
      <div class="progress-track">
        <div class="progress-fill" [style.width.%]="status.progressPercent"></div>
      </div>

      <!-- Stage label -->
      <div class="stage-label">{{ status.currentMessage || status.stage }}</div>

      <!-- Agent pills -->
      <div class="agent-pills" *ngIf="status.agents?.length">
        <div class="ap-item" *ngFor="let agent of status.agents" [class]="agentClass(agent)">
          <span class="ap-icon">
            {{ agent.isComplete ? (agent.hasError ? '✕' : '✓') : agent.isRunning ? '◌' : '○' }}
          </span>
          <span class="ap-name">{{ friendlyName(agent.agentType) }}</span>
          <span class="ap-score" *ngIf="agent.score != null">{{ agent.score }}</span>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .pipeline-card {
      background: var(--bg-primary);
      border: 0.5px solid var(--border);
      border-radius: 12px;
      padding: 18px;
      margin-bottom: 20px;
    }
    .pc-header { display: flex; justify-content: space-between; align-items: center; margin-bottom: 12px; }
    .pc-title { display: flex; align-items: center; gap: 8px; font-size: 14px; font-weight: 500; color: var(--text-primary); }
    .pc-dot {
      width: 8px; height: 8px; border-radius: 50%;
      background: #1D4ED8;
    }
    .pulse { animation: pulse 1.2s ease-in-out infinite; }
    @keyframes pulse {
      0%, 100% { opacity: 1; transform: scale(1); }
      50% { opacity: 0.5; transform: scale(0.85); }
    }
    .pc-pct { font-size: 13px; font-weight: 600; color: #1D4ED8; }

    .progress-track { height: 6px; background: var(--bg-secondary); border-radius: 3px; overflow: hidden; margin-bottom: 8px; }
    .progress-fill { height: 100%; background: linear-gradient(90deg, #1D4ED8, #60A5FA); border-radius: 3px; transition: width 0.4s ease; }

    .stage-label { font-size: 12px; color: var(--text-secondary); margin-bottom: 14px; }

    .agent-pills { display: flex; flex-wrap: wrap; gap: 6px; }
    .ap-item {
      display: flex; align-items: center; gap: 4px;
      padding: 4px 10px; border-radius: 14px; font-size: 11px;
      border: 0.5px solid var(--border); background: var(--bg-secondary);
      color: var(--text-secondary);
    }
    .ap-item.running { background: #EFF6FF; border-color: #BFDBFE; color: #1e40af; }
    .ap-item.complete { background: #EAF3DE; border-color: #BBD99B; color: #2E5C0E; }
    .ap-item.error { background: #FEE2E2; border-color: #FECACA; color: #991B1B; }
    .ap-icon { font-size: 12px; }
    .ap-icon.spin { animation: spin 0.8s linear infinite; }
    @keyframes spin { to { transform: rotate(360deg); } }
    .ap-score { font-weight: 700; margin-left: 2px; }
    .ap-name { white-space: nowrap; }
  `]
})
export class PipelineProgressComponent {
  @Input() status!: PipelineStatus;

  agentClass(agent: any): string {
    if (agent.hasError) return 'ap-item error';
    if (agent.isComplete) return 'ap-item complete';
    if (agent.isRunning) return 'ap-item running';
    return 'ap-item';
  }

  friendlyName(agentType: string): string {
    const map: Record<string, string> = {
      Fundamental: 'Fundamental', Valuation: 'Valuation',
      Technical: 'Technical', NewsSentiment: 'News',
      Risk: 'Risk', MacroSector: 'Macro', Critic: 'Critic', Portfolio: 'Portfolio'
    };
    return map[agentType] || agentType;
  }
}
