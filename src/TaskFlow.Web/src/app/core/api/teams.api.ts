import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AddTeamMemberRequest,
  CreateTeamRequest,
  TeamDashboard,
  TeamDetail,
  TeamMember,
  TeamRole,
  TeamSummary,
  UpdateTeamRequest,
} from './models';

@Injectable({ providedIn: 'root' })
export class TeamsApi {
  private readonly http = inject(HttpClient);

  listMine(): Observable<TeamSummary[]> {
    return this.http.get<TeamSummary[]>('/api/teams');
  }

  getById(teamId: string): Observable<TeamDetail> {
    return this.http.get<TeamDetail>(`/api/teams/${teamId}`);
  }

  getDashboard(teamId: string): Observable<TeamDashboard> {
    return this.http.get<TeamDashboard>(`/api/teams/${teamId}/dashboard`);
  }

  create(body: CreateTeamRequest): Observable<TeamDetail> {
    return this.http.post<TeamDetail>('/api/teams', body);
  }

  update(teamId: string, body: UpdateTeamRequest): Observable<TeamDetail> {
    return this.http.put<TeamDetail>(`/api/teams/${teamId}`, body);
  }

  delete(teamId: string): Observable<boolean> {
    return this.http.delete<boolean>(`/api/teams/${teamId}`);
  }

  getMembers(teamId: string, activeOnly?: boolean): Observable<TeamMember[]> {
    let params = new HttpParams();
    if (activeOnly !== undefined) {
      params = params.set('activeOnly', String(activeOnly));
    }
    return this.http.get<TeamMember[]>(`/api/teams/${teamId}/members`, { params });
  }

  addMember(teamId: string, body: AddTeamMemberRequest): Observable<TeamMember> {
    return this.http.post<TeamMember>(`/api/teams/${teamId}/members`, body);
  }

  updateMemberRole(teamId: string, userId: string, role: TeamRole): Observable<TeamMember> {
    return this.http.put<TeamMember>(`/api/teams/${teamId}/members/${userId}/role`, { role });
  }

  removeMember(teamId: string, userId: string): Observable<boolean> {
    return this.http.delete<boolean>(`/api/teams/${teamId}/members/${userId}`);
  }
}
