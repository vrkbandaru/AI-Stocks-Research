import { Injectable } from '@angular/core';
import { Subject } from 'rxjs';

/**
 * Simple bus so any component can tell the sidebar
 * "a new report is ready — please refresh your watchlist".
 */
@Injectable({ providedIn: 'root' })
export class WatchlistService {
  private readonly _refresh$ = new Subject<void>();
  readonly refresh$ = this._refresh$.asObservable();

  notifyRefresh(): void {
    this._refresh$.next();
  }
}
