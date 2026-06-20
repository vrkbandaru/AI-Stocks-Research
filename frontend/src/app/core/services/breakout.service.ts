import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse, BreakoutScanResult } from '../models/models';

@Injectable({ providedIn: 'root' })
export class BreakoutService {
  private readonly base = environment.apiUrl;

  constructor(private http: HttpClient) {}

  /**
   * Scans the default broad NSE/BSE universe for technical breakout
   * (bullish) and breakdown (bearish) candidates.
   */
  scan(minSignalScore = 60): Observable<BreakoutScanResult> {
    return this.http
      .get<ApiResponse<BreakoutScanResult>>(`${this.base}/breakout/scan?minSignalScore=${minSignalScore}`)
      .pipe(map(r => r.data));
  }

  /** Scans a custom ticker list instead of the default universe. */
  scanCustom(tickers: string[], minSignalScore = 60): Observable<BreakoutScanResult> {
    return this.http
      .post<ApiResponse<BreakoutScanResult>>(`${this.base}/breakout/scan`, { tickers, minSignalScore })
      .pipe(map(r => r.data));
  }
}
