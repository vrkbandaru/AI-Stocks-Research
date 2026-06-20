import { Component, OnInit, HostListener, ElementRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { AiModelService } from '../../../core/services/ai-model.service';
import { AiModelOption } from '../../../core/models/models';

@Component({
  selector: 'app-ai-model-selector',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ai-selector" [class.open]="open">
      <button class="ai-trigger" (click)="toggle($event)" [disabled]="loading">
        <span class="ai-dot" [class.dot-ok]="activeModel?.isAvailable" [class.dot-warn]="!activeModel?.isAvailable"></span>
        <span class="ai-provider-icon">{{ providerIcon(activeModel?.provider) }}</span>
        <span class="ai-label">{{ activeModel?.displayName || (loading ? 'Loading…' : 'Select AI model') }}</span>
        <span class="ai-caret">▾</span>
      </button>

      <div class="ai-dropdown" *ngIf="open" (click)="$event.stopPropagation()">
        <div class="ai-dropdown-header">
          <span>AI Model</span>
          <button class="ai-refresh" (click)="refresh()" title="Refresh availability">↻</button>
        </div>

        <div class="ai-group" *ngFor="let group of groupedModels">
          <div class="ai-group-label">{{ providerIcon(group.provider) }} {{ group.provider }}</div>

          <div
            class="ai-option"
            *ngFor="let m of group.models"
            [class.selected]="m.id === activeModelId"
            [class.disabled]="!m.isAvailable"
            (click)="select(m)"
          >
            <span class="ai-option-status" [class.ok]="m.isAvailable" [class.fail]="!m.isAvailable">
              {{ m.isAvailable ? '●' : '○' }}
            </span>
            <div class="ai-option-text">
              <span class="ai-option-name">{{ m.modelName || m.displayName }}</span>
              <span class="ai-option-reason" *ngIf="!m.isAvailable && m.unavailableReason">
                {{ m.unavailableReason }}
              </span>
            </div>
            <span class="ai-option-default" *ngIf="m.isDefault">default</span>
            <span class="ai-option-check" *ngIf="m.id === activeModelId">✓</span>
          </div>
        </div>

        <div class="ai-empty" *ngIf="!groupedModels.length && !loading">
          No AI providers configured. Add Azure AI Foundry or Ollama settings in appsettings.json.
        </div>

        <div class="ai-test-row">
          <button class="ai-test-btn" (click)="testModel()" [disabled]="testing || !activeModel?.isAvailable">
            {{ testing ? 'Testing…' : '⚡ Test connection' }}
          </button>
          <span class="ai-test-result" *ngIf="testResult" [class.ok]="testResult.success" [class.fail]="!testResult.success">
            {{ testResult.success ? '✓ ' + testResult.elapsedMs + 'ms' : '✗ Failed' }}
          </span>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .ai-selector { position: relative; }
    .ai-trigger {
      display: flex; align-items: center; gap: 6px;
      padding: 6px 12px; border-radius: 20px;
      background: var(--bg-secondary); border: 0.5px solid var(--border);
      color: var(--text-primary); font-size: 12px; cursor: pointer;
      transition: all 0.15s; max-width: 220px;
    }
    .ai-trigger:hover { border-color: #1D4ED8; }
    .ai-trigger:disabled { opacity: 0.6; cursor: wait; }
    .ai-dot { width: 7px; height: 7px; border-radius: 50%; flex-shrink: 0; }
    .dot-ok { background: #16a34a; }
    .dot-warn { background: #dc2626; }
    .ai-provider-icon { font-size: 13px; }
    .ai-label { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; max-width: 140px; }
    .ai-caret { font-size: 9px; color: var(--text-tertiary); margin-left: 2px; }

    .ai-dropdown {
      position: absolute; top: calc(100% + 8px); right: 0;
      width: 320px; max-height: 420px; overflow-y: auto;
      background: var(--bg-primary); border: 0.5px solid var(--border);
      border-radius: 12px; box-shadow: 0 12px 32px rgba(0,0,0,0.18);
      z-index: 500; padding: 10px;
    }
    .ai-dropdown-header {
      display: flex; align-items: center; justify-content: space-between;
      font-size: 11px; font-weight: 600; color: var(--text-tertiary);
      text-transform: uppercase; letter-spacing: 0.06em;
      padding: 2px 6px 8px;
    }
    .ai-refresh { background: none; border: none; color: var(--text-tertiary); cursor: pointer; font-size: 13px; }
    .ai-refresh:hover { color: var(--text-primary); }

    .ai-group { margin-bottom: 8px; }
    .ai-group-label {
      font-size: 11px; font-weight: 600; color: var(--text-secondary);
      padding: 4px 6px; text-transform: uppercase; letter-spacing: 0.04em;
    }
    .ai-option {
      display: flex; align-items: center; gap: 8px;
      padding: 8px 10px; border-radius: 8px; cursor: pointer;
      transition: background 0.12s;
    }
    .ai-option:hover:not(.disabled) { background: var(--bg-secondary); }
    .ai-option.selected { background: var(--bg-info); }
    .ai-option.disabled { cursor: not-allowed; opacity: 0.55; }
    .ai-option-status { font-size: 10px; flex-shrink: 0; }
    .ai-option-status.ok { color: #16a34a; }
    .ai-option-status.fail { color: #dc2626; }
    .ai-option-text { flex: 1; display: flex; flex-direction: column; gap: 1px; min-width: 0; }
    .ai-option-name { font-size: 13px; color: var(--text-primary); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .ai-option-reason { font-size: 10px; color: var(--text-tertiary); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .ai-option-default {
      font-size: 9px; padding: 2px 6px; border-radius: 8px;
      background: var(--bg-tertiary); color: var(--text-tertiary); flex-shrink: 0;
    }
    .ai-option-check { color: #1D4ED8; font-size: 13px; flex-shrink: 0; }

    .ai-empty { font-size: 12px; color: var(--text-secondary); padding: 16px 10px; text-align: center; line-height: 1.5; }

    .ai-test-row {
      display: flex; align-items: center; gap: 10px;
      padding: 10px 6px 4px; border-top: 0.5px solid var(--border-light); margin-top: 6px;
    }
    .ai-test-btn {
      padding: 6px 12px; border-radius: 8px; font-size: 12px;
      background: var(--bg-secondary); border: 0.5px solid var(--border);
      color: var(--text-primary); cursor: pointer;
    }
    .ai-test-btn:hover:not(:disabled) { border-color: #1D4ED8; }
    .ai-test-btn:disabled { opacity: 0.5; cursor: not-allowed; }
    .ai-test-result { font-size: 12px; }
    .ai-test-result.ok { color: #16a34a; }
    .ai-test-result.fail { color: #dc2626; }
  `]
})
export class AiModelSelectorComponent implements OnInit {
  open = false;
  loading = false;
  testing = false;
  activeModelId: string | null = null;
  models: AiModelOption[] = [];
  testResult: { success: boolean; elapsedMs: number } | null = null;

  constructor(
    private aiModelService: AiModelService,
    private elRef: ElementRef
  ) {}

  ngOnInit(): void {
    this.refresh();
    this.aiModelService.models$.subscribe(m => this.models = m);
    this.aiModelService.activeModelId$.subscribe(id => this.activeModelId = id);
    this.aiModelService.loading$.subscribe(l => this.loading = l);
  }

  refresh(): void {
    this.aiModelService.refresh().subscribe();
  }

  toggle(event: MouseEvent): void {
    event.stopPropagation();
    this.open = !this.open;
  }

  @HostListener('document:click')
  closeOnOutsideClick(): void {
    this.open = false;
  }

  select(model: AiModelOption): void {
    if (!model.isAvailable) return;
    this.aiModelService.selectModel(model.id).subscribe(() => {
      this.testResult = null;
      this.open = false;
    });
  }

  testModel(): void {
    this.testing = true;
    this.testResult = null;
    this.aiModelService.testActiveModel().subscribe({
      next: res => { this.testResult = { success: res.success, elapsedMs: res.elapsedMs }; this.testing = false; },
      error: () => { this.testResult = { success: false, elapsedMs: 0 }; this.testing = false; }
    });
  }

  get activeModel(): AiModelOption | undefined {
    return this.models.find(m => m.id === this.activeModelId);
  }

  get groupedModels(): { provider: string; models: AiModelOption[] }[] {
    const groups = new Map<string, AiModelOption[]>();
    for (const m of this.models) {
      const key = m.provider;
      if (!groups.has(key)) groups.set(key, []);
      groups.get(key)!.push(m);
    }
    return Array.from(groups.entries()).map(([provider, models]) => ({ provider, models }));
  }

  providerIcon(provider?: string): string {
    if (provider === 'AzureFoundry') return '☁️';
    if (provider === 'Ollama') return '🖥️';
    return '🤖';
  }
}
