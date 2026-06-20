import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, Observable, map, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AiModelOption, AiModelsResponse } from '../models/models';

/**
 * Manages the selectable AI backend (Azure AI Foundry, Ollama, ...) used by
 * the agent pipeline for narrative summaries. The active selection lives on
 * the server (process-wide) — this service just reflects and changes it.
 */
@Injectable({ providedIn: 'root' })
export class AiModelService {
  private readonly base = environment.apiUrl;

  private readonly _models$ = new BehaviorSubject<AiModelOption[]>([]);
  private readonly _activeModelId$ = new BehaviorSubject<string | null>(null);
  private readonly _loading$ = new BehaviorSubject<boolean>(false);

  readonly models$ = this._models$.asObservable();
  readonly activeModelId$ = this._activeModelId$.asObservable();
  readonly loading$ = this._loading$.asObservable();

  constructor(private http: HttpClient) {}

  refresh(): Observable<AiModelsResponse> {
    this._loading$.next(true);
    return this.http.get<AiModelsResponse>(`${this.base}/aimodels`).pipe(
      tap(res => {
        this._models$.next(res.data ?? []);
        this._activeModelId$.next(res.activeModelId ?? null);
        this._loading$.next(false);
      })
    );
  }

  selectModel(modelId: string): Observable<AiModelOption> {
    return this.http.post<{ success: boolean; data: AiModelOption }>(
      `${this.base}/aimodels/select`, { modelId }
    ).pipe(
      map(res => res.data),
      tap(model => {
        if (model) this._activeModelId$.next(model.id);
      })
    );
  }

  testActiveModel(): Observable<{ success: boolean; model: string; reply: string; elapsedMs: number }> {
    return this.http.post<{ success: boolean; model: string; reply: string; elapsedMs: number }>(
      `${this.base}/aimodels/test`, {}
    );
  }

  get currentModels(): AiModelOption[] {
    return this._models$.value;
  }
}
