import { Component, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink, RouterLinkActive, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { Subject, takeUntil, debounceTime, distinctUntilChanged, switchMap, of } from 'rxjs';
import { ResearchService } from '../../core/services/research.service';
import { WatchlistService } from '../../core/services/watchlist.service';
import { StockSummary, TickerSearchResult } from '../../core/models/models';

@Component({
  selector: 'app-sidebar',
  standalone: true,
  imports: [CommonModule, RouterLink, RouterLinkActive, FormsModule],
  template: `
    <aside class="sidebar">

      <!-- Search — live NSE/BSE search by ticker, company name, or ISIN -->
      <div class="sidebar-section">
        <div class="search-box">
          <span class="search-icon">⌕</span>
          <input type="text" placeholder="Search company, ticker or ISIN…"
            [(ngModel)]="searchQuery" (keyup.enter)="goAnalyze()"
            (ngModelChange)="onSearchChange($event)" class="search-input" autocomplete="off" />
          <span class="search-spinner" *ngIf="searching">◌</span>
          <button *ngIf="searchQuery && !searching" class="search-clear" (click)="clearSearch()">✕</button>
        </div>
        <div class="autocomplete" *ngIf="suggestions.length && searchQuery.length > 0">
          <div class="autocomplete-item" *ngFor="let s of suggestions" (click)="selectSuggestion(s)">
            <span class="ac-ticker">{{ s.symbol }}</span>
            <span class="ac-name">{{ s.name }}</span>
            <span class="ac-exchange">{{ s.exchange }}</span>
          </div>
        </div>
        <div class="search-empty" *ngIf="searchQuery.length >= 2 && !searching && !suggestions.length">
          No NSE/BSE match for "{{ searchQuery }}" — press Enter to try analyzing it directly.
        </div>
      </div>

      <!-- Watchlist -->
      <div class="sidebar-section">
        <div class="sidebar-label">
          Watchlist
          <button class="refresh-btn" (click)="loadUniverse()" title="Refresh">↻</button>
        </div>

        <div *ngIf="loading" class="loading-chips">
          <div class="skeleton-row" *ngFor="let i of [1,2,3,4]"></div>
        </div>

        <div *ngFor="let stock of watchlist" class="stock-item"
          [routerLink]="['/research', stock.ticker]" routerLinkActive="active">
          <div class="stock-info">
            <span class="stock-ticker">{{ stock.ticker }}</span>
            <span class="stock-sector">{{ stock.sector }}</span>
          </div>
          <div class="stock-right">
            <span class="stock-price">₹{{ stock.price | number:'1.0-0' }}</span>
            <span class="badge" [class]="badgeClass(stock.recommendation)">
              {{ stock.recommendation || 'Pending' }}
            </span>
          </div>
        </div>
      </div>

      <!-- Sectors -->
      <div class="sidebar-section">
        <div class="sidebar-label">Sectors</div>
        <div class="sector-chips">
          <span *ngFor="let sector of sectors" class="sector-chip"
            [class.selected]="activeSector === sector" (click)="filterBySector(sector)">
            {{ sector }}
          </span>
        </div>
      </div>

      <!-- CTA -->
      <div class="sidebar-section sidebar-cta">
        <button class="btn-analyze" (click)="openAnalyzeModal()">
          <span class="btn-icon">⚡</span> Analyze New Stock
        </button>
      </div>
    </aside>

    <!-- Analyze modal -->
    <div class="modal-overlay" *ngIf="showAnalyzeModal" (click)="closeModal()">
      <div class="modal" (click)="$event.stopPropagation()">
        <div class="modal-header">
          <span class="modal-title">Analyze a Stock</span>
          <button class="modal-close" (click)="closeModal()">✕</button>
        </div>
        <div class="modal-body">
          <p class="modal-hint">Search any NSE / BSE listed company by name, ticker, or ISIN.</p>
          <div class="modal-search-box">
            <input type="text" class="modal-input" [(ngModel)]="modalTicker"
              placeholder="e.g. Paradeep Phosphates, RELIANCE, INE088F01024"
              (ngModelChange)="onModalSearchChange($event)"
              (keyup.enter)="submitAnalyze()" />
          </div>
          <div class="modal-suggestions" *ngIf="modalSuggestions.length">
            <div class="modal-suggestion-item" *ngFor="let s of modalSuggestions" (click)="pickModalSuggestion(s)">
              <span class="ac-ticker">{{ s.symbol }}</span>
              <span class="ac-name">{{ s.name }}</span>
              <span class="ac-exchange">{{ s.exchange }}</span>
            </div>
          </div>
          <div class="quick-picks">
            <span class="qp-label">Quick picks:</span>
            <span class="qp-chip" *ngFor="let t of quickPicks" (click)="modalTicker = t">{{ t }}</span>
          </div>
        </div>
        <div class="modal-footer">
          <button class="btn-secondary" (click)="closeModal()">Cancel</button>
          <button class="btn-primary" [disabled]="!modalTicker.trim()" (click)="submitAnalyze()">
            Run Analysis →
          </button>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .sidebar { width:230px; flex-shrink:0; background:var(--bg-secondary); border-right:0.5px solid var(--border); display:flex; flex-direction:column; overflow-y:auto; padding-bottom:16px; }
    .sidebar-section { padding:14px 14px 0; position:relative; }
    .sidebar-label { font-size:10px; font-weight:600; color:var(--text-tertiary); text-transform:uppercase; letter-spacing:.08em; margin-bottom:8px; display:flex; align-items:center; justify-content:space-between; }
    .refresh-btn { background:none; border:none; color:var(--text-tertiary); cursor:pointer; font-size:14px; padding:0 2px; line-height:1; }
    .refresh-btn:hover { color:var(--text-primary); }

    .search-box { display:flex; align-items:center; background:var(--bg-primary); border:0.5px solid var(--border); border-radius:8px; padding:6px 10px; gap:6px; }
    .search-icon { color:var(--text-tertiary); font-size:16px; }
    .search-input { flex:1; border:none; outline:none; background:transparent; font-size:13px; color:var(--text-primary); min-width: 0; }
    .search-input::placeholder { color:var(--text-tertiary); }
    .search-clear { background:none; border:none; color:var(--text-tertiary); cursor:pointer; font-size:12px; }
    .search-spinner { font-size: 13px; color: var(--text-tertiary); animation: spin 0.8s linear infinite; }
    @keyframes spin { to { transform: rotate(360deg); } }
    .search-empty { font-size: 11px; color: var(--text-tertiary); padding: 6px 2px; line-height: 1.4; }

    .autocomplete { position:absolute; top:100%; left:14px; right:14px; background:var(--bg-primary); border:0.5px solid var(--border); border-radius:8px; box-shadow:0 4px 16px rgba(0,0,0,.12); z-index:200; overflow:hidden; max-height: 280px; overflow-y: auto; }
    .autocomplete-item { display:flex; align-items:center; gap:8px; padding:8px 12px; cursor:pointer; font-size:13px; border-bottom:0.5px solid var(--border-light); }
    .autocomplete-item:last-child { border-bottom:none; }
    .autocomplete-item:hover { background:var(--bg-secondary); }
    .ac-ticker { font-weight:600; color:var(--text-primary); min-width:64px; flex-shrink: 0; }
    .ac-name { flex:1; color:var(--text-secondary); font-size:12px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }
    .ac-exchange { font-size: 10px; color: var(--text-tertiary); background: var(--bg-secondary); padding: 2px 6px; border-radius: 6px; flex-shrink: 0; }

    .stock-item { display:flex; align-items:center; justify-content:space-between; padding:8px 10px; border-radius:7px; cursor:pointer; margin-bottom:2px; text-decoration:none; transition:background .12s; }
    .stock-item:hover { background:var(--bg-primary); }
    .stock-item.active { background:var(--bg-primary); border:0.5px solid var(--border); }
    .stock-info { display:flex; flex-direction:column; gap:1px; }
    .stock-ticker { font-size:13px; font-weight:600; color:var(--text-primary); }
    .stock-sector { font-size:11px; color:var(--text-secondary); }
    .stock-right { display:flex; flex-direction:column; align-items:flex-end; gap:3px; }
    .stock-price { font-size:12px; color:var(--text-secondary); }

    .badge { font-size:10px; padding:2px 7px; border-radius:10px; font-weight:600; }
    .badge-buy { background:#EAF3DE; color:#2E5C0E; }
    .badge-hold { background:#FEF3C7; color:#854F0B; }
    .badge-sell { background:#FEE2E2; color:#991B1B; }
    .badge-pending { background:var(--bg-tertiary); color:var(--text-tertiary); }

    .sector-chips { display:flex; flex-wrap:wrap; gap:6px; }
    .sector-chip { font-size:11px; padding:4px 10px; border-radius:12px; background:var(--bg-primary); color:var(--text-secondary); border:0.5px solid var(--border); cursor:pointer; transition:all .12s; }
    .sector-chip.selected { background:var(--bg-info); color:var(--text-info); border-color:var(--border-info); }

    .sidebar-cta { margin-top:12px; }
    .btn-analyze { width:100%; padding:10px 14px; background:#1D4ED8; color:#fff; border:none; border-radius:8px; font-size:13px; font-weight:500; cursor:pointer; display:flex; align-items:center; justify-content:center; gap:6px; transition:background .15s; }
    .btn-analyze:hover { background:#1e40af; }

    .skeleton-row { height:44px; background:linear-gradient(90deg,var(--bg-primary) 25%,var(--border-light) 50%,var(--bg-primary) 75%); background-size:200%; animation:shimmer 1.4s infinite; border-radius:7px; margin-bottom:4px; }
    @keyframes shimmer { 0%{background-position:200% 0} 100%{background-position:-200% 0} }

    .modal-overlay { position:fixed; inset:0; background:rgba(0,0,0,.45); display:flex; align-items:center; justify-content:center; z-index:1000; animation:fadeIn .15s ease; }
    @keyframes fadeIn { from{opacity:0} to{opacity:1} }
    .modal { background:var(--bg-primary); border-radius:14px; border:0.5px solid var(--border); width:460px; max-width:94vw; box-shadow:0 20px 60px rgba(0,0,0,.2); animation:slideUp .18s ease; }
    @keyframes slideUp { from{transform:translateY(20px);opacity:0} to{transform:none;opacity:1} }
    .modal-header { display:flex; align-items:center; justify-content:space-between; padding:18px 20px 14px; border-bottom:0.5px solid var(--border-light); }
    .modal-title { font-size:16px; font-weight:600; color:var(--text-primary); }
    .modal-close { background:none; border:none; color:var(--text-tertiary); font-size:16px; cursor:pointer; padding:2px 6px; border-radius:4px; }
    .modal-body { padding:18px 20px; }
    .modal-hint { font-size:13px; color:var(--text-secondary); margin-bottom:14px; }
    .modal-search-box { position: relative; }
    .modal-input { width:100%; padding:11px 14px; font-size:15px; font-weight:500; border:1.5px solid var(--border); border-radius:9px; background:var(--bg-secondary); color:var(--text-primary); outline:none; transition:border-color .15s; }
    .modal-input:focus { border-color:#1D4ED8; }
    .modal-input::placeholder { font-weight:400; }
    .modal-suggestions { margin-top: 8px; border: 0.5px solid var(--border); border-radius: 9px; max-height: 220px; overflow-y: auto; }
    .modal-suggestion-item { display: flex; align-items: center; gap: 8px; padding: 9px 12px; cursor: pointer; font-size: 13px; border-bottom: 0.5px solid var(--border-light); }
    .modal-suggestion-item:last-child { border-bottom: none; }
    .modal-suggestion-item:hover { background: var(--bg-secondary); }
    .quick-picks { display:flex; align-items:center; gap:8px; margin-top:12px; flex-wrap:wrap; }
    .qp-label { font-size:11px; color:var(--text-tertiary); }
    .qp-chip { font-size:11px; font-weight:600; padding:3px 10px; border-radius:12px; background:var(--bg-tertiary); color:var(--text-secondary); cursor:pointer; border:0.5px solid var(--border); transition:all .12s; }
    .qp-chip:hover { background:var(--bg-info); color:var(--text-info); border-color:var(--border-info); }
    .modal-footer { display:flex; gap:10px; justify-content:flex-end; padding:14px 20px 18px; border-top:0.5px solid var(--border-light); }
    .btn-secondary { padding:9px 18px; border-radius:8px; border:0.5px solid var(--border); background:transparent; color:var(--text-secondary); font-size:13px; cursor:pointer; }
    .btn-primary { padding:9px 20px; border-radius:8px; border:none; background:#1D4ED8; color:#fff; font-size:13px; font-weight:500; cursor:pointer; }
    .btn-primary:disabled { opacity:.5; cursor:not-allowed; }
  `]
})
export class SidebarComponent implements OnInit, OnDestroy {
  watchlist: StockSummary[] = [];
  allStocks: StockSummary[] = [];
  suggestions: TickerSearchResult[] = [];
  modalSuggestions: TickerSearchResult[] = [];
  loading = true;
  searching = false;
  searchQuery = '';
  activeSector = '';
  showAnalyzeModal = false;
  modalTicker = '';
  sectors = ['Defense', 'Renewable', 'Infra', 'Technology', 'Banking', 'FMCG'];
  quickPicks = ['HAL', 'BEL', 'WAAREE', 'AVANTEL', 'DIXON', 'IRFC'];

  private destroy$ = new Subject<void>();
  private searchInput$ = new Subject<string>();
  private modalSearchInput$ = new Subject<string>();

  constructor(
    private researchService: ResearchService,
    private watchlistService: WatchlistService,
    private router: Router
  ) {}

  ngOnInit(): void {
    this.loadUniverse();

    this.watchlistService.refresh$
      .pipe(takeUntil(this.destroy$))
      .subscribe(() => this.loadUniverse());

    // Live NSE/BSE search — debounced, calls the backend search endpoint
    // which queries Yahoo Finance directly (not limited to the local watchlist).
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

    this.modalSearchInput$
      .pipe(
        debounceTime(300),
        distinctUntilChanged(),
        switchMap(q => {
          if (!q || q.trim().length < 2) return of([] as TickerSearchResult[]);
          return this.researchService.searchTickers(q);
        }),
        takeUntil(this.destroy$)
      )
      .subscribe({
        next: results => { this.modalSuggestions = results; },
        error: () => { this.modalSuggestions = []; }
      });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadUniverse(): void {
    this.loading = true;
    this.researchService.getUniverse().subscribe({
      next: stocks => {
        this.allStocks = stocks;
        this.watchlist = this.activeSector
          ? stocks.filter(s => s.sector.toLowerCase().includes(this.activeSector.toLowerCase()))
          : stocks;
        this.loading = false;
      },
      error: () => { this.loading = false; }
    });
  }

  onSearchChange(value: string): void {
    if (!value || value.trim().length < 2) { this.suggestions = []; this.searching = false; }
    this.searchInput$.next(value);
  }

  onModalSearchChange(value: string): void {
    if (!value || value.trim().length < 2) this.modalSuggestions = [];
    this.modalSearchInput$.next(value);
  }

  selectSuggestion(s: TickerSearchResult): void {
    this.searchQuery = '';
    this.suggestions = [];
    this.router.navigate(['/research', s.symbol]);
  }

  pickModalSuggestion(s: TickerSearchResult): void {
    this.modalTicker = s.symbol;
    this.modalSuggestions = [];
  }

  goAnalyze(): void {
    // If the user already picked a live-search result, suggestions[0] is the best match.
    // Otherwise fall back to whatever they typed (treated as a raw ticker).
    const best = this.suggestions[0];
    const t = best ? best.symbol : this.searchQuery.trim().toUpperCase();
    if (!t) return;
    this.searchQuery = '';
    this.suggestions = [];
    this.router.navigate(['/research', t]);
  }

  clearSearch(): void { this.searchQuery = ''; this.suggestions = []; }

  filterBySector(sector: string): void {
    this.activeSector = this.activeSector === sector ? '' : sector;
    this.watchlist = this.activeSector
      ? this.allStocks.filter(s => s.sector.toLowerCase().includes(this.activeSector.toLowerCase()))
      : this.allStocks;
  }

  openAnalyzeModal(): void { this.modalTicker = ''; this.modalSuggestions = []; this.showAnalyzeModal = true; }
  closeModal(): void { this.showAnalyzeModal = false; this.modalTicker = ''; this.modalSuggestions = []; }

  submitAnalyze(): void {
    const t = this.modalTicker.trim().toUpperCase();
    if (!t) return;
    this.closeModal();
    this.router.navigate(['/research', t]);
  }

  badgeClass(rec: string): string {
    const r = (rec || '').toLowerCase();
    if (r === 'buy')  return 'badge badge-buy';
    if (r === 'hold') return 'badge badge-hold';
    if (r === 'sell') return 'badge badge-sell';
    return 'badge badge-pending';
  }
}
