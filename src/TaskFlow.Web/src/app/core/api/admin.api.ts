import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AdminTeam,
  AdminTeamDetail,
  AdminUser,
  AuditLogEntry,
  BroadcastAnnouncementRequest,
  Paginated,
  SystemAnnouncement,
} from './models';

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

  getTeamDetail(teamId: string): Observable<AdminTeamDetail> {
    return this.http.get<AdminTeamDetail>(`/api/admin/teams/${teamId}`);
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

  getUsers(
    query: { search?: string; isActive?: boolean; page?: number; pageSize?: number } = {},
  ): Observable<Paginated<AdminUser>> {
    let params = new HttpParams();
    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }
    if (query.isActive !== undefined) {
      params = params.set('isActive', String(query.isActive));
    }
    if (query.page !== undefined) {
      params = params.set('page', String(query.page));
    }
    if (query.pageSize !== undefined) {
      params = params.set('pageSize', String(query.pageSize));
    }
    return this.http.get<Paginated<AdminUser>>('/api/admin/users', { params });
  }

  setUserActive(userId: string, isActive: boolean): Observable<AdminUser> {
    return this.http.patch<AdminUser>(`/api/admin/users/${userId}/status`, { isActive });
  }

  deleteUser(userId: string): Observable<boolean> {
    return this.http.delete<boolean>(`/api/admin/users/${userId}`);
  }

  getAuditLogs(
    query: {
      action?: string;
      targetType?: string;
      search?: string;
      page?: number;
      pageSize?: number;
    } = {},
  ): Observable<Paginated<AuditLogEntry>> {
    let params = new HttpParams();
    if (query.action?.trim()) {
      params = params.set('action', query.action.trim());
    }
    if (query.targetType?.trim()) {
      params = params.set('targetType', query.targetType.trim());
    }
    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }
    if (query.page !== undefined) {
      params = params.set('page', String(query.page));
    }
    if (query.pageSize !== undefined) {
      params = params.set('pageSize', String(query.pageSize));
    }
    return this.http.get<Paginated<AuditLogEntry>>('/api/admin/audit-logs', { params });
  }

  getAnnouncements(): Observable<SystemAnnouncement[]> {
    return this.http.get<SystemAnnouncement[]>('/api/admin/announcements');
  }

  broadcastAnnouncement(body: BroadcastAnnouncementRequest): Observable<SystemAnnouncement> {
    return this.http.post<SystemAnnouncement>('/api/admin/announcements', body);
  }
}
