import { Component, OnInit } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { CommonModule } from '@angular/common';
import { TopbarComponent } from './layout/topbar/topbar.component';
import { SidebarComponent } from './layout/sidebar/sidebar.component';
import { SignalRService } from './core/services/signalr.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, CommonModule, TopbarComponent, SidebarComponent],
  template: `
    <div class="app-shell">
      <app-topbar></app-topbar>
      <div class="app-body">
        <app-sidebar></app-sidebar>
        <main class="app-content">
          <router-outlet></router-outlet>
        </main>
      </div>
    </div>
  `,
  styles: [`
    .app-shell { display: flex; flex-direction: column; height: 100vh; overflow: hidden; }
    .app-body { display: flex; flex: 1; overflow: hidden; }
    .app-content { flex: 1; overflow-y: auto; background: var(--bg-tertiary); }
  `]
})
export class AppComponent implements OnInit {
  constructor(private signalR: SignalRService) {}
  ngOnInit(): void {
    this.signalR.connect().catch(err => console.warn('SignalR connection failed:', err));
  }
}
