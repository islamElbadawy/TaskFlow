import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { TaskAttachment, User } from './models';

@Injectable({ providedIn: 'root' })
export class MediaApi {
  private readonly http = inject(HttpClient);

  uploadAvatar(file: File): Observable<User> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.put<User>('/api/users/me/avatar', form);
  }

  deleteAvatar(): Observable<User> {
    return this.http.delete<User>('/api/users/me/avatar');
  }

  listTaskAttachments(teamId: string, taskId: string): Observable<TaskAttachment[]> {
    return this.http.get<TaskAttachment[]>(`/api/teams/${teamId}/tasks/${taskId}/attachments`);
  }

  uploadTaskAttachment(teamId: string, taskId: string, file: File): Observable<TaskAttachment> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<TaskAttachment>(`/api/teams/${teamId}/tasks/${taskId}/attachments`, form);
  }

  fetchAttachmentBlob(
    teamId: string,
    taskId: string,
    attachmentId: string,
    size: 'thumb' | 'full' = 'full',
  ): Observable<Blob> {
    const params = new HttpParams().set('size', size);
    return this.http.get(`/api/teams/${teamId}/tasks/${taskId}/attachments/${attachmentId}/content`, {
      params,
      responseType: 'blob',
    });
  }

  deleteTaskAttachment(teamId: string, taskId: string, attachmentId: string): Observable<void> {
    return this.http
      .delete<boolean>(`/api/teams/${teamId}/tasks/${taskId}/attachments/${attachmentId}`)
      .pipe(map(() => undefined));
  }
}
