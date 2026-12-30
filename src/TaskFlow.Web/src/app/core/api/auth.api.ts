import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AuthProviders,
  ChangePasswordRequest,
  LoginRequest,
  LoginResponse,
  RegisterRequest,
  User,
} from './models';

@Injectable({ providedIn: 'root' })
export class AuthApi {
  private readonly http = inject(HttpClient);

  getProviders(): Observable<AuthProviders> {
    return this.http.get<AuthProviders>('/api/auth/providers');
  }

  register(body: RegisterRequest): Observable<User> {
    return this.http.post<User>('/api/auth/register', body);
  }

  login(body: LoginRequest): Observable<LoginResponse> {
    return this.http.post<LoginResponse>('/api/auth/login', body);
  }

  loginWithGoogle(idToken: string): Observable<LoginResponse> {
    return this.http.post<LoginResponse>('/api/auth/google', { idToken });
  }

  changePassword(body: ChangePasswordRequest): Observable<boolean> {
    return this.http.post<boolean>('/api/auth/change-password', body);
  }

  forgotPassword(email: string): Observable<boolean> {
    return this.http.post<boolean>('/api/auth/forgot-password', { email });
  }

  resetPassword(token: string, newPassword: string): Observable<boolean> {
    return this.http.post<boolean>('/api/auth/reset-password', { token, newPassword });
  }
}
