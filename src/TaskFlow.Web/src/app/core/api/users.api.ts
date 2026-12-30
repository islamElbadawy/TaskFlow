import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { UpdateUserRequest, User } from './models';

@Injectable({ providedIn: 'root' })
export class UsersApi {
  private readonly http = inject(HttpClient);

  me(): Observable<User> {
    return this.http.get<User>('/api/users/me');
  }

  update(id: string, body: UpdateUserRequest): Observable<User> {
    return this.http.put<User>(`/api/users/${id}`, body);
  }

  delete(id: string): Observable<boolean> {
    return this.http.delete<boolean>(`/api/users/${id}`);
  }
}
