import { ChangeDetectionStrategy, Component, OnDestroy, effect, inject, input } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { LucideKanban, LucideList, LucideUsers } from '@lucide/angular';
import { TeamRole } from '../../core/api/models';
import { TranslationService } from '../../core/i18n/translation.service';
import { TeamContextStore } from '../../core/teams/team-context.store';
import { AppButtonLink } from '../../shared/ui/button';
import { AppEmptyState } from '../../shared/ui/empty-state';
import { AppErrorState } from '../../shared/ui/error-state';
import { AppSkeleton } from '../../shared/ui/skeleton';

@Component({
  selector: 'app-team-layout',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    AppSkeleton,
    AppErrorState,
    AppEmptyState,
    AppButtonLink,
    LucideKanban,
    LucideList,
    LucideUsers,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (teamContext.loadingTeam() && !teamContext.activeTeam()) {
      <app-skeleton kind="dashboard" />
    } @else if (teamContext.teamErrorStatus() === 403) {
      <div class="max-w-lg mx-auto mt-12 text-center">
        <app-empty-state [message]="teamContext.teamError() || i18n.t('teamAccessDenied')" />
        <a routerLink="/dashboard" appButton variant="quiet" class="mt-4">
          {{ i18n.t('backToDashboard') }}
        </a>
      </div>
    } @else if (teamContext.teamErrorStatus() === 404) {
      <div class="max-w-lg mx-auto mt-12 text-center">
        <app-empty-state [message]="i18n.t('teamNotFound')" />
        <a routerLink="/dashboard" appButton variant="quiet" class="mt-4">
          {{ i18n.t('backToDashboard') }}
        </a>
      </div>
    } @else if (teamContext.teamErrorStatus()) {
      <app-error-state (retry)="reload()" />
    } @else if (teamContext.activeTeam(); as team) {
      <div class="mb-6">
        <div class="flex flex-wrap items-start justify-between gap-4">
          <div class="min-w-0">
            <div class="flex items-center gap-3 flex-wrap">
              <h1 class="display text-[26px] sm:text-[32px] leading-tight font-extrabold truncate">
                <bdi>{{ team.name }}</bdi>
              </h1>
              <span
                class="inline-flex items-center h-6 px-2.5 rounded-full text-xs font-bold shrink-0"
                [class.bg-flow/15]="team.myRole === 'Admin'"
                [class.text-flow]="team.myRole === 'Admin'"
                [class.bg-amber/15]="team.myRole === 'Manager'"
                [class.text-amber]="team.myRole === 'Manager'"
                [class.bg-sunk]="team.myRole === 'Member'"
                [class.text-slate]="team.myRole === 'Member'"
              >
                {{ roleLabel(team.myRole) }}
              </span>
            </div>
            @if (team.description) {
              <p class="text-slate text-sm mt-1 max-w-2xl"><bdi>{{ team.description }}</bdi></p>
            }
          </div>

          <span class="text-xs text-slate font-medium mt-1.5">
            {{ i18n.dict().memberCount(team.memberCount) }}
          </span>
        </div>

        <nav
          class="flex items-center gap-1 mt-5 border-b border-line"
          [attr.aria-label]="team.name"
        >
          <a
            [routerLink]="['/teams', team.id, 'board']"
            routerLinkActive="text-ink border-flow font-bold"
            class="tf-transition flex items-center gap-2 h-10 px-3.5 text-sm text-slate hover:text-ink border-b-2 border-transparent -mb-px whitespace-nowrap"
          >
            <svg lucideKanban class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
            <span>{{ i18n.t('board') }}</span>
          </a>
          <a
            [routerLink]="['/teams', team.id, 'tasks']"
            routerLinkActive="text-ink border-flow font-bold"
            class="tf-transition flex items-center gap-2 h-10 px-3.5 text-sm text-slate hover:text-ink border-b-2 border-transparent -mb-px whitespace-nowrap"
          >
            <svg lucideList class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
            <span>{{ i18n.t('tasks') }}</span>
          </a>
          <a
            [routerLink]="['/teams', team.id, 'members']"
            routerLinkActive="text-ink border-flow font-bold"
            class="tf-transition flex items-center gap-2 h-10 px-3.5 text-sm text-slate hover:text-ink border-b-2 border-transparent -mb-px whitespace-nowrap"
          >
            <svg lucideUsers class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
            <span>{{ i18n.t('members') }}</span>
          </a>
        </nav>
      </div>

      <router-outlet />
    }
  `,
})
export class TeamLayout implements OnDestroy {
  readonly teamId = input.required<string>();
  protected readonly teamContext = inject(TeamContextStore);
  protected readonly i18n = inject(TranslationService);

  constructor() {
    effect(() => {
      const id = this.teamId();
      if (id) {
        this.teamContext.loadTeam(id);
      }
    });
  }

  ngOnDestroy(): void {
    this.teamContext.clearActiveTeam();
  }

  reload(): void {
    this.teamContext.loadTeam(this.teamId());
  }

  roleLabel(role: TeamRole): string {
    if (role === 'Admin') return this.i18n.t('roleAdmin');
    if (role === 'Manager') return this.i18n.t('roleManager');
    return this.i18n.t('roleMember');
  }
}
