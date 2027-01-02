import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, finalize, of, tap } from 'rxjs';
import { TeamDetail, TeamMember, TeamRole, TeamSummary } from '../api/models';
import { TeamsApi } from '../api/teams.api';
import { ApiError } from '../http/api-error';

@Injectable({ providedIn: 'root' })
export class TeamContextStore {
  private readonly teamsApi = inject(TeamsApi);

  private readonly _myTeams = signal<TeamSummary[]>([]);
  private readonly _activeTeam = signal<TeamDetail | null>(null);
  private readonly _members = signal<TeamMember[]>([]);
  private readonly _loadingTeam = signal(false);
  private readonly _teamErrorStatus = signal<number | null>(null);
  private readonly _teamError = signal<string | null>(null);
  private lastMyTeamsLoadedAt = 0;
  private static readonly MY_TEAMS_TTL_MS = 30_000;

  readonly myTeams = this._myTeams.asReadonly();
  readonly activeTeam = this._activeTeam.asReadonly();
  readonly activeTeamId = computed(() => this._activeTeam()?.id ?? null);
  readonly myRole = computed<TeamRole | null>(() => this._activeTeam()?.myRole ?? null);
  readonly members = this._members.asReadonly();
  readonly activeMembers = computed(() => this._members().filter((m) => m.isActive));
  readonly loadingTeam = this._loadingTeam.asReadonly();
  readonly teamErrorStatus = this._teamErrorStatus.asReadonly();
  readonly teamError = this._teamError.asReadonly();

  loadMyTeams(force = true): Observable<TeamSummary[]> {
    if (!force && this._myTeams().length > 0 && Date.now() - this.lastMyTeamsLoadedAt < TeamContextStore.MY_TEAMS_TTL_MS) {
      return of(this._myTeams());
    }
    return this.teamsApi.listMine().pipe(
      tap((teams) => {
        this._myTeams.set(teams);
        this.lastMyTeamsLoadedAt = Date.now();
      }),
      catchError(() => of(this._myTeams())),
    );
  }

  loadTeam(teamId: string): void {
    this._loadingTeam.set(true);
    this._teamErrorStatus.set(null);
    this._teamError.set(null);
    this._activeTeam.set(null);
    this._members.set([]);

    this.teamsApi
      .getById(teamId)
      .pipe(finalize(() => this._loadingTeam.set(false)))
      .subscribe({
        next: (team) => {
          this._activeTeam.set(team);
          this.refreshMembers(teamId);
        },
        error: (err: unknown) => {
          const apiErr = err instanceof ApiError ? err : null;
          this._teamErrorStatus.set(apiErr?.status ?? 500);
          this._teamError.set(apiErr?.detail ?? null);
        },
      });
  }

  refreshActiveTeam(): void {
    const id = this._activeTeam()?.id;
    if (!id) return;
    this.teamsApi.getById(id).subscribe({
      next: (team) => this._activeTeam.set(team),
    });
  }

  refreshMembers(teamId: string | null = this._activeTeam()?.id ?? null): void {
    if (!teamId) return;
    this.teamsApi.getMembers(teamId).subscribe({
      next: (members) => {
        if (this._activeTeam()?.id === teamId) {
          this._members.set(members);
        }
      },
    });
  }

  setActiveTeam(team: TeamDetail): void {
    this._activeTeam.set(team);
    this._teamErrorStatus.set(null);
    this._teamError.set(null);
  }

  clearActiveTeam(): void {
    this._activeTeam.set(null);
    this._members.set([]);
    this._teamErrorStatus.set(null);
    this._teamError.set(null);
  }

  reset(): void {
    this._myTeams.set([]);
    this.lastMyTeamsLoadedAt = 0;
    this.clearActiveTeam();
  }
}
