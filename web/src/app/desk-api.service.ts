import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Branding, CaseDetail, GovernanceEntry, QueueResponse, Scorecard, Versions } from './models';

@Injectable({ providedIn: 'root' })
export class DeskApi {
  constructor(private readonly http: HttpClient) {}

  branding() {
    return this.http.get<Branding>('/api/branding');
  }

  versions() {
    return this.http.get<Versions>('/api/versions');
  }

  queue() {
    return this.http.get<QueueResponse>('/api/cases');
  }

  case(id: string) {
    return this.http.get<CaseDetail>(`/api/cases/${id}`);
  }

  governance() {
    return this.http.get<GovernanceEntry[]>('/api/governance');
  }

  scorecard() {
    return this.http.get<Scorecard>('/api/scorecard');
  }

  decide(id: string, body: { decision: string; reviewer: string; note?: string; editedBody?: string }) {
    return this.http.post<CaseDetail>(`/api/cases/${id}/decisions`, body);
  }
}
