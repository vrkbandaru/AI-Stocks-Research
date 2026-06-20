import { Injectable, OnDestroy } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { BehaviorSubject, Subject } from 'rxjs';
import { environment } from '../../../environments/environment';
import { PipelineStatus, StockReport } from '../models/models';

@Injectable({ providedIn: 'root' })
export class SignalRService implements OnDestroy {
  private connection: signalR.HubConnection | null = null;
  private readonly pipelineUpdate$ = new Subject<PipelineStatus>();
  private readonly reportComplete$ = new Subject<StockReport>();
  private readonly connectionState$ = new BehaviorSubject<string>('Disconnected');

  pipelineUpdates$ = this.pipelineUpdate$.asObservable();
  reportCompletes$ = this.reportComplete$.asObservable();
  connectionState = this.connectionState$.asObservable();

  async connect(): Promise<void> {
    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(environment.hubUrl)
      .withAutomaticReconnect()
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    this.connection.on('PipelineUpdate', (status: PipelineStatus) => this.pipelineUpdate$.next(status));
    this.connection.on('ReportComplete', (report: StockReport) => this.reportComplete$.next(report));

    this.connection.onreconnecting(() => this.connectionState$.next('Reconnecting'));
    this.connection.onreconnected(() => this.connectionState$.next('Connected'));
    this.connection.onclose(() => this.connectionState$.next('Disconnected'));

    await this.connection.start();
    this.connectionState$.next('Connected');
  }

  async joinRun(runId: string): Promise<void> {
    await this.connection?.invoke('JoinRunGroup', runId);
  }

  async leaveRun(runId: string): Promise<void> {
    await this.connection?.invoke('LeaveRunGroup', runId);
  }

  async disconnect(): Promise<void> {
    await this.connection?.stop();
  }

  ngOnDestroy(): void {
    this.disconnect();
  }
}
