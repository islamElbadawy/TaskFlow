import { ChangeDetectionStrategy, Component, OnDestroy, computed, effect, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { LucideKanban, LucideList, LucideUsers } from '@lucide/angular';
import { filter } from 'rxjs';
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
            [class.text-ink]="isBoardActive()"
            [class.border-flow]="isBoardActive()"
            [class.font-bold]="isBoardActive()"
            [class.text-slate]="!isBoardActive()"
            [class.border-transparent]="!isBoardActive()"
            [attr.aria-current]="isBoardActive() ? 'page' : null"
            class="tf-transition flex items-center gap-2 h-10 px-3.5 text-sm hover:text-ink border-b-2 -mb-px whitespace-nowrap"
          >
            <svg lucideKanban class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
            <span>{{ i18n.t('board') }}</span>
          </a>
          <a
            [routerLink]="['/teams', team.id, 'tasks']"
            [class.text-ink]="isTasksActive()"
            [class.border-flow]="isTasksActive()"
            [class.font-bold]="isTasksActive()"
            [class.text-slate]="!isTasksActive()"
            [class.border-transparent]="!isTasksActive()"
            [attr.aria-current]="isTasksActive() ? 'page' : null"
            class="tf-transition flex items-center gap-2 h-10 px-3.5 text-sm hover:text-ink border-b-2 -mb-px whitespace-nowrap"
          >
            <svg lucideList class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
            <span>{{ i18n.t('tasks') }}</span>
          </a>
          <a
            [routerLink]="['/teams', team.id, 'members']"
            [class.text-ink]="isMembersActive()"
            [class.border-flow]="isMembersActive()"
            [class.font-bold]="isMembersActive()"
            [class.text-slate]="!isMembersActive()"
            [class.border-transparent]="!isMembersActive()"
            [attr.aria-current]="isMembersActive() ? 'page' : null"
            class="tf-transition flex items-center gap-2 h-10 px-3.5 text-sm hover:text-ink border-b-2 -mb-px whitespace-nowrap"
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
  private readonly router = inject(Router);
  protected readonly teamContext = inject(TeamContextStore);
  protected readonly i18n = inject(TranslationService);

  private readonly currentUrl = signal(this.router.url);
  protected readonly isBoardActive = computed(() =>
    /\/teams\/[^/]+\/board(?:$|[/?#])/.test(this.currentUrl()),
  );
  protected readonly isTasksActive = computed(() =>
    /\/teams\/[^/]+\/tasks(?:$|[/?#/])/.test(this.currentUrl()),
  );
  protected readonly isMembersActive = computed(() =>
    /\/teams\/[^/]+\/members(?:$|[/?#])/.test(this.currentUrl()),
  );

  constructor() {
    this.router.events
      .pipe(
        filter((e): e is NavigationEnd => e instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe((e) => this.currentUrl.set(e.urlAfterRedirects));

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
