import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AdminTeam, BroadcastAnnouncementRequest, SystemAnnouncement } from './models';

@Injectable({ providedIn: 'root' })
export class AdminApi {
  private readonly http = inject(HttpClient);

  getTeams(query: { search?: string; isSuspended?: boolean } = {}): Observable<AdminTeam[]> {
    let params = new HttpParams();
    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }
    if (query.isSuspended !== undefined) {
      params = params.set('isSuspended', String(query.isSuspended));
    }
    return this.http.get<AdminTeam[]>('/api/admin/teams', { params });
  }

  setTeamSuspended(
    teamId: string,
    isSuspended: boolean,
    reason?: string,
  ): Observable<AdminTeam> {
    return this.http.patch<AdminTeam>(`/api/admin/teams/${teamId}/suspend`, {
      isSuspended,
      reason: isSuspended ? (reason ?? '').trim() : null,
    });
  }

  getAnnouncements(): Observable<SystemAnnouncement[]> {
    return this.http.get<SystemAnnouncement[]>('/api/admin/announcements');
  }

  broadcastAnnouncement(body: BroadcastAnnouncementRequest): Observable<SystemAnnouncement> {
    return this.http.post<SystemAnnouncement>('/api/admin/announcements', body);
  }
}
