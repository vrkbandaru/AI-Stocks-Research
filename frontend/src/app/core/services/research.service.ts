import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  ApiResponse, NewsItem, StockReport, StockSummary, TickerSearchResult
} from '../models/models';

@Injectable({ providedIn: 'root' })
export class ResearchService {
  private readonly base = environment.apiUrl;

  constructor(private http: HttpClient) {}

  getUniverse(): Observable<StockSummary[]> {
    return this.http.get<ApiResponse<StockSummary[]>>(`${this.base}/research/universe`)
      .pipe(map(r => r.data));
  }

  /**
   * Searches NSE/BSE for any stock by company name, ticker, or ISIN — not limited
   * to the default watchlist universe. Powers the autocomplete in the search box.
   * e.g. searchTickers('Paradeep Phosphates') or searchTickers('INE088F01024')
   */
  searchTickers(query: string): Observable<TickerSearchResult[]> {
    if (!query || query.trim().length < 2) return new Observable(sub => { sub.next([]); sub.complete(); });
    const encoded = encodeURIComponent(query.trim());
    return this.http.get<ApiResponse<TickerSearchResult[]>>(`${this.base}/research/search?q=${encoded}`)
      .pipe(map(r => r.data));
  }

  analyzeStock(ticker: string): Observable<StockReport> {
    return this.http.post<ApiResponse<StockReport>>(`${this.base}/research/analyze`, { ticker })
      .pipe(map(r => r.data));
  }

  batchAnalyze(tickers: string[]): Observable<StockReport[]> {
    return this.http.post<ApiResponse<StockReport[]>>(`${this.base}/research/batch`, { tickers })
      .pipe(map(r => r.data));
  }

  getLatestReport(ticker: string): Observable<StockReport> {
    return this.http.get<ApiResponse<StockReport>>(`${this.base}/research/${ticker}/latest`)
      .pipe(map(r => r.data));
  }

  getReport(id: string): Observable<StockReport> {
    return this.http.get<ApiResponse<StockReport>>(`${this.base}/research/reports/${id}`)
      .pipe(map(r => r.data));
  }

  getAllReports(page = 1, pageSize = 20): Observable<StockReport[]> {
    return this.http.get<ApiResponse<StockReport[]>>(`${this.base}/research/reports?page=${page}&pageSize=${pageSize}`)
      .pipe(map(r => r.data));
  }

  getNews(ticker: string, days = 30): Observable<NewsItem[]> {
    return this.http.get<ApiResponse<NewsItem[]>>(`${this.base}/research/${ticker}/news?days=${days}`)
      .pipe(map(r => r.data));
  }
}
