import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse, CalibrationDashboard } from '../models/models';

@Injectable({ providedIn: 'root' })
export class CalibrationService {
  private readonly base = environment.apiUrl;

  constructor(private http: HttpClient) {}

  /** Historical hit-rate dashboard — how often past calls turned out right. */
  getDashboard(): Observable<CalibrationDashboard> {
    return this.http
      .get<ApiResponse<CalibrationDashboard>>(`${this.base}/calibration/dashboard`)
      .pipe(map(r => r.data));
  }

  /** Manually trigger grading instead of waiting for the hourly background job. */
  runNow(): Observable<{ success: boolean; gradedCount: number }> {
    return this.http.post<{ success: boolean; gradedCount: number }>(
      `${this.base}/calibration/run-now`, {}
    );
  }
}
