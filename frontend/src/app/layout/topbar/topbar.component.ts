import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AiModelSelectorComponent } from '../../shared/components/ai-model-selector/ai-model-selector.component';

@Component({
  selector: 'app-topbar',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, AiModelSelectorComponent],
  template: `
    <header class="topbar">
      <div class="logo">
        <div class="logo-mark">IA</div>
        <div class="logo-text">
          <span class="brand">IndiaResearch<span class="accent">AI</span></span>
          <span class="tagline">13-agent stock analysis · NSE / BSE · Live data</span>
        </div>
      </div>
      <nav class="nav">
        <a routerLink="/research"     routerLinkActive="active" class="nav-link">Research</a>
        <a routerLink="/portfolio"    routerLinkActive="active" class="nav-link">Portfolio</a>
        <a routerLink="/breakouts"    routerLinkActive="active" class="nav-link nav-brk">📈 Breakouts</a>
        <a routerLink="/track-record" routerLinkActive="active" class="nav-link nav-cal">🎯 Track Record</a>
        <a routerLink="/history"      routerLinkActive="active" class="nav-link">History</a>
        <a routerLink="/diagnostics"  routerLinkActive="active" class="nav-link nav-diag">🔧 Diagnostics</a>
        <app-ai-model-selector class="nav-ai-selector"></app-ai-model-selector>
      </nav>
    </header>
  `,
  styles: [`
    .topbar {
      display:flex; align-items:center; justify-content:space-between;
      padding:12px 20px;
      background:var(--bg-primary);
      border-bottom:0.5px solid var(--border);
      position:sticky; top:0; z-index:100;
    }
    .logo { display:flex; align-items:center; gap:10px; }
    .logo-mark {
      width:30px; height:30px; background:#1D4ED8; border-radius:7px;
      display:flex; align-items:center; justify-content:center;
      color:#fff; font-size:12px; font-weight:700; flex-shrink:0;
    }
    .logo-text { display:flex; flex-direction:column; }
    .brand { font-size:15px; font-weight:500; color:var(--text-primary); }
    .accent { color:#1D4ED8; }
    .tagline { font-size:11px; color:var(--text-secondary); }
    .nav { display:flex; align-items:center; gap:4px; }
    .nav-link {
      padding:6px 14px; border-radius:20px; font-size:13px;
      color:var(--text-secondary); text-decoration:none;
      border:0.5px solid transparent; transition:all 0.15s;
    }
    .nav-link:hover { background:var(--bg-secondary); color:var(--text-primary); }
    .nav-link.active { background:var(--bg-info); color:var(--text-info); border-color:var(--border-info); }
    .nav-diag { font-size:12px; }
    .nav-brk { font-size:12px; }
    .nav-cal { font-size:12px; }
    .nav-ai-selector { margin-left: 10px; }
  `]
})
export class TopbarComponent {}
