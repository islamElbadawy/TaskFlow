import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { LucideKanban, LucideList, LucidePlus, LucideUsers } from '@lucide/angular';
import { finalize } from 'rxjs';
import { Dashboard, TaskPriority, TeamRole, TeamSummary } from '../../core/api/models';
import { TeamsApi } from '../../core/api/teams.api';
import { AuthStore } from '../../core/auth/auth.store';
import { TranslationService } from '../../core/i18n/translation.service';
import { TeamContextStore } from '../../core/teams/team-context.store';
import { ToastService } from '../../core/toast/toast.service';
import { WelcomeTourService } from '../../shared/tour/welcome-tour.service';
import { StaggerDirective } from '../../shared/motion/stagger.directive';
import { AppAvatar } from '../../shared/ui/avatar';
import { AppButton } from '../../shared/ui/button';
import { AppDueTick } from '../../shared/ui/due-tick';
import { AppEmptyState } from '../../shared/ui/empty-state';
import { AppErrorState } from '../../shared/ui/error-state';
import { AppSkeleton } from '../../shared/ui/skeleton';
import { AppStatusDot } from '../../shared/ui/status-dot';

type TeamFilter = 'all' | 'managed' | 'member';

const PRIORITY_BAR: Record<TaskPriority, string> = {
  Low: 'bg-todo/50',
  Medium: 'bg-amber',
  High: 'bg-heat',
};

@Component({
  selector: 'app-dashboard-page',
  imports: [
    RouterLink,
    FormsModule,
    StaggerDirective,
    AppButton,
    AppSkeleton,
    AppErrorState,
    AppEmptyState,
    AppDueTick,
    AppStatusDot,
    AppAvatar,
    LucidePlus,
    LucideKanban,
    LucideList,
    LucideUsers,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section appStagger>
      <div class="flex items-start justify-between gap-4 flex-wrap">
        <div>
          <h1 class="display text-[28px] sm:text-[34px] leading-tight font-extrabold" tabindex="-1">
            {{ headline() }}
          </h1>
          <p class="text-slate mt-2">{{ todayLabel() }}</p>
        </div>

        <app-button data-tour="create-team" (click)="toggleCreateForm()">
          <svg lucidePlus class="size-[18px]" [strokeWidth]="2" aria-hidden="true"></svg>
          <span>{{ i18n.t('createTeam') }}</span>
        </app-button>
      </div>

      <!-- Create team inline card -->
      @if (showCreateForm()) {
        <form
          class="mt-6 bg-panel border border-flow/40 rounded-2xl p-6 max-w-xl"
          (submit)="onCreateTeam($event)"
        >
          <h2 class="text-lg font-bold">{{ i18n.t('newTeamTitle') }}</h2>

          <div class="mt-4 space-y-4">
            <label class="block">
              <span class="block text-sm font-bold mb-1.5">{{ i18n.t('teamName') }}</span>
              <input
                type="text"
                name="name"
                required
                maxlength="120"
                class="tf-transition h-10 px-3 rounded-[var(--radius-control)] bg-paper border border-line text-sm w-full hover:border-slate/50"
                [(ngModel)]="newTeamName"
              />
            </label>

            <label class="block">
              <span class="block text-sm font-bold mb-1.5">
                {{ i18n.t('teamDescription') }}
                <span class="font-normal text-slate">{{ i18n.t('optional') }}</span>
              </span>
              <textarea
                name="description"
                rows="2"
                maxlength="500"
                class="tf-transition px-3 py-2 rounded-[var(--radius-control)] bg-paper border border-line text-sm w-full resize-y hover:border-slate/50"
                [(ngModel)]="newTeamDescription"
              ></textarea>
            </label>
          </div>

          <div class="mt-5 flex items-center gap-2">
            <app-button type="submit" [busy]="creatingTeam()">
              {{ i18n.t('createTeam') }}
            </app-button>
            <app-button variant="quiet" (click)="showCreateForm.set(false)">
              {{ i18n.t('cancel') }}
            </app-button>
          </div>
        </form>
      }

      @if (dashboard.isLoading()) {
        <app-skeleton kind="dashboard" />
      } @else if (dashboard.error()) {
        <div class="mt-8">
          <app-error-state (retry)="reload()" />
        </div>
      } @else if (dashboard.value(); as data) {
        <!-- My Teams -->
        <div class="mt-10">
          <div class="flex items-center justify-between gap-4 flex-wrap mb-4">
            <h2 class="text-lg font-bold">{{ i18n.t('myTeams') }}</h2>

            @if (data.teams.length > 0) {
              <div
                class="flex p-0.5 rounded-[var(--radius-control)] bg-sunk border border-line"
                role="group"
              >
                @for (opt of filterOptions; track opt.value) {
                  <button
                    type="button"
                    class="tf-transition h-8 px-3 rounded-lg text-[13px] cursor-pointer"
                    [class.bg-panel]="teamFilter() === opt.value"
                    [class.text-ink]="teamFilter() === opt.value"
                    [class.font-bold]="teamFilter() === opt.value"
                    [class.shadow-xs]="teamFilter() === opt.value"
                    [class.text-slate]="teamFilter() !== opt.value"
                    [attr.aria-pressed]="teamFilter() === opt.value"
                    (click)="teamFilter.set(opt.value)"
                  >
                    {{ i18n.t(opt.labelKey) }}
                  </button>
                }
              </div>
            }
          </div>

          @if (data.teams.length === 0) {
            <app-empty-state
              [message]="i18n.t('noTeamsYet')"
              [actionLabel]="i18n.t('createTeam')"
              (action)="showCreateForm.set(true)"
            />
          } @else if (filteredTeams().length === 0) {
            <app-empty-state [message]="i18n.t('noTeamsMatchFilter')" />
          } @else {
            <div class="grid sm:grid-cols-2 lg:grid-cols-3 gap-4">
              @for (team of filteredTeams(); track team.id) {
                <article
                  class="bg-panel border rounded-2xl p-5 flex flex-col justify-between tf-transition"
                  [class.border-line]="!team.isSuspended"
                  [class.hover:border-flow/50]="!team.isSuspended"
                  [class.border-heat/45]="team.isSuspended"
                  [class.opacity-85]="team.isSuspended"
                >
                  <div>
                    <div class="flex items-start justify-between gap-2">
                      @if (team.isSuspended) {
                        <span class="display text-lg font-extrabold truncate text-slate">
                          <bdi>{{ team.name }}</bdi>
                        </span>
                        <span class="inline-flex items-center h-6 px-2 rounded-full text-[11px] font-bold shrink-0 bg-heat-soft text-heat">
                          {{ i18n.t('suspended') }}
                        </span>
                      } @else {
                        <a
                          [routerLink]="['/teams', team.id, 'board']"
                          class="display text-lg font-extrabold hover:text-flow tf-transition truncate"
                        >
                          <bdi>{{ team.name }}</bdi>
                        </a>
                        <span
                          class="inline-flex items-center h-6 px-2 rounded-full text-[11px] font-bold shrink-0"
                          [class.bg-flow/15]="team.myRole === 'Admin'"
                          [class.text-flow]="team.myRole === 'Admin'"
                          [class.bg-amber/15]="team.myRole === 'Manager'"
                          [class.text-amber]="team.myRole === 'Manager'"
                          [class.bg-sunk]="team.myRole === 'Member'"
                          [class.text-slate]="team.myRole === 'Member'"
                        >
                          {{ roleLabel(team.myRole) }}
                        </span>
                      }
                    </div>

                    @if (team.isSuspended) {
                      <p class="text-heat text-xs mt-2 font-medium">
                        {{ team.suspensionReason || i18n.t('teamSuspendedDefault') }}
                      </p>
                    } @else if (team.description) {
                      <p class="text-slate text-xs mt-1.5 line-clamp-2">
                        <bdi>{{ team.description }}</bdi>
                      </p>
                    }

                    <!-- Mini progress bar -->
                    <div class="mt-4">
                      <div class="flex h-2 rounded-full overflow-hidden bg-sunk gap-[2px]">
                        @if (team.tasks.total > 0) {
                          <div
                            class="bg-todo/55"
                            [style.flex-grow]="team.tasks.todo"
                          ></div>
                          <div
                            class="bg-flow"
                            [style.flex-grow]="team.tasks.inProgress"
                          ></div>
                          <div
                            class="bg-ink"
                            [style.flex-grow]="team.tasks.done"
                          ></div>
                        }
                      </div>
                      <div class="flex items-center justify-between text-xs text-slate mt-2">
                        <span class="num">{{ i18n.dict().memberCount(team.memberCount) }}</span>
                        <span class="flex items-center gap-2">
                          <span class="num">{{ i18n.formatNumber(team.tasks.total) }} {{ i18n.t('tasks') }}</span>
                          @if (team.overdueTasks > 0) {
                            <span class="text-heat font-bold">
                              {{ i18n.dict().overdueCount(team.overdueTasks) }}
                            </span>
                          }
                        </span>
                      </div>
                    </div>
                  </div>

                  <div class="mt-4 pt-3 border-t border-line flex items-center gap-1">
                    @if (team.isSuspended) {
                      <span class="text-xs text-slate font-medium h-8 inline-flex items-center">
                        {{ i18n.t('teamLockedLabel') }}
                      </span>
                    } @else {
                      <a
                        [routerLink]="['/teams', team.id, 'board']"
                        class="tf-transition inline-flex items-center gap-1.5 h-8 px-2.5 rounded-lg text-xs font-bold text-slate hover:text-ink hover:bg-ink/5"
                      >
                        <svg lucideKanban class="size-3.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                        <span>{{ i18n.t('board') }}</span>
                      </a>
                      <a
                        [routerLink]="['/teams', team.id, 'tasks']"
                        class="tf-transition inline-flex items-center gap-1.5 h-8 px-2.5 rounded-lg text-xs font-bold text-slate hover:text-ink hover:bg-ink/5"
                      >
                        <svg lucideList class="size-3.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                        <span>{{ i18n.t('tasks') }}</span>
                      </a>
                      <a
                        [routerLink]="['/teams', team.id, 'members']"
                        class="tf-transition inline-flex items-center gap-1.5 h-8 px-2.5 rounded-lg text-xs font-bold text-slate hover:text-ink hover:bg-ink/5 ms-auto"
                      >
                        <svg lucideUsers class="size-3.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                        <span>{{ i18n.t('members') }}</span>
                      </a>
                    }
                  </div>
                </article>
              }
            </div>
          }
        </div>

        <!-- Cross-team summary + Recent tasks -->
        <div class="grid lg:grid-cols-[1fr_300px] gap-6 mt-10">
          <div class="bg-panel border border-line rounded-2xl p-6">
            <h2 class="text-lg font-bold">{{ i18n.t('recentTasks') }}</h2>

            @if (data.recentTasks.length === 0) {
              <p class="text-slate mt-5 text-[14px]">{{ i18n.t('noRecentTasks') }}</p>
            } @else {
              <ul class="mt-4 divide-y divide-line">
                @for (task of data.recentTasks; track task.id) {
                  <li>
                    <a
                      [routerLink]="['/teams', task.teamId, 'tasks', task.id]"
                      class="tf-transition flex items-center gap-3 py-3 -mx-2 px-2 rounded-lg hover:bg-ink/[.04]"
                    >
                      <span
                        class="w-[3px] h-8 rounded-full shrink-0"
                        [class]="priorityBar(task.priority)"
                        aria-hidden="true"
                      ></span>
                      <div class="min-w-0 flex-1">
                        <span class="font-bold text-[14px] block truncate">
                          <bdi>{{ task.title }}</bdi>
                        </span>
                        <span class="text-xs text-slate inline-flex items-center gap-1.5 mt-0.5">
                          <span class="px-1.5 py-0.5 rounded bg-sunk text-[11px] font-medium">
                            <bdi>{{ task.teamName }}</bdi>
                          </span>
                          <app-status-dot [status]="task.status" />
                        </span>
                      </div>
                      <app-due-tick [dueDate]="task.dueDate" [status]="task.status" />
                      @if (task.assignedToName) {
                        <app-avatar [name]="task.assignedToName" [avatarUrl]="task.assignedToAvatarUrl" size="sm" />
                      }
                    </a>
                  </li>
                }
              </ul>
            }
          </div>

          <aside data-tour="your-work" class="bg-panel border border-line rounded-2xl p-6 h-fit">
            <h2 class="text-lg font-bold">{{ i18n.t('yourWork') }}</h2>
            <dl class="mt-4 space-y-3 text-sm">
              <div class="flex items-center justify-between">
                <dt class="text-slate">{{ i18n.t('statusTodo') }}</dt>
                <dd class="font-bold num">{{ i18n.formatNumber(data.myAssignedTasks.todo) }}</dd>
              </div>
              <div class="flex items-center justify-between">
                <dt class="text-slate">{{ i18n.t('statusInProgress') }}</dt>
                <dd class="font-bold num text-flow">{{ i18n.formatNumber(data.myAssignedTasks.inProgress) }}</dd>
              </div>
              <div class="flex items-center justify-between">
                <dt class="text-slate">{{ i18n.t('statusDone') }}</dt>
                <dd class="font-bold num">{{ i18n.formatNumber(data.myAssignedTasks.done) }}</dd>
              </div>
              <div class="pt-3 border-t border-line flex items-center justify-between">
                <dt class="text-slate">{{ i18n.t('openCreated') }}</dt>
                <dd class="font-bold num">{{ i18n.formatNumber(data.myOpenCreatedTasks) }}</dd>
              </div>
              <div class="flex items-center justify-between">
                <dt class="text-slate">{{ i18n.t('dueThisWeek') }}</dt>
                <dd class="font-bold num">{{ i18n.formatNumber(data.dueSoonTasks) }}</dd>
              </div>
              <div class="flex items-center justify-between">
                <dt class="text-slate">{{ i18n.t('overdueOnly') }}</dt>
                <dd class="font-bold num" [class.text-heat]="data.overdueTasks > 0">
                  {{ i18n.formatNumber(data.overdueTasks) }}
                </dd>
              </div>
              <div class="flex items-center justify-between">
                <dt class="text-slate">{{ i18n.t('unreadNotifications') }}</dt>
                <dd class="font-bold num">
                  <a routerLink="/notifications" class="hover:underline text-flow">
                    {{ i18n.formatNumber(data.unreadNotifications) }}
                  </a>
                </dd>
              </div>
            </dl>
          </aside>
        </div>
      }
    </section>
  `,
})
export class DashboardPage {
  private readonly teamsApi = inject(TeamsApi);
  private readonly auth = inject(AuthStore);
  private readonly teamContext = inject(TeamContextStore);
  private readonly welcomeTour = inject(WelcomeTourService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(TranslationService);

  private autoTourChecked = false;

  protected readonly dashboard = httpResource<Dashboard>(() => '/api/dashboard');
  protected readonly teamFilter = signal<TeamFilter>('all');
  protected readonly showCreateForm = signal(false);
  protected readonly creatingTeam = signal(false);

  protected newTeamName = '';
  protected newTeamDescription = '';

  protected readonly filterOptions: readonly {
    value: TeamFilter;
    labelKey: 'allTeamsFilter' | 'managedTeamsFilter' | 'memberTeamsFilter';
  }[] = [
    { value: 'all', labelKey: 'allTeamsFilter' },
    { value: 'managed', labelKey: 'managedTeamsFilter' },
    { value: 'member', labelKey: 'memberTeamsFilter' },
  ];

  protected readonly filteredTeams = computed<TeamSummary[]>(() => {
    const teams = this.dashboard.value()?.teams ?? [];
    const filter = this.teamFilter();
    if (filter === 'managed') return teams.filter((t) => t.myRole === 'Admin' || t.myRole === 'Manager');
    if (filter === 'member') return teams.filter((t) => t.myRole === 'Member');
    return teams;
  });

  protected readonly headline = computed(() => {
    const data = this.dashboard.value();
    if (!data) return this.i18n.t('today');
    return this.i18n.dict().dashboardHeadline(data.myAssignedTasks.inProgress, data.overdueTasks);
  });

  protected readonly todayLabel = computed(() =>
    new Intl.DateTimeFormat(this.i18n.dict().locale, {
      weekday: 'long',
      day: 'numeric',
      month: 'long',
    }).format(new Date()),
  );

  constructor() {
    this.teamContext.loadMyTeams().subscribe();

    effect(() => {
      const data = this.dashboard.value();
      const user = this.auth.user();
      if (!data || !user || this.autoTourChecked) return;

      this.autoTourChecked = true;
      untracked(() => {
        this.welcomeTour.maybeAutoStart(user, data.teams.length);
      });
    });
  }

  reload(): void {
    this.dashboard.reload();
    this.teamContext.loadMyTeams().subscribe();
  }

  toggleCreateForm(): void {
    this.showCreateForm.update((v) => !v);
  }

  onCreateTeam(event: Event): void {
    event.preventDefault();
    const name = this.newTeamName.trim();
    if (!name) return;

    this.creatingTeam.set(true);
    this.teamsApi
      .create({ name, description: this.newTeamDescription })
      .pipe(finalize(() => this.creatingTeam.set(false)))
      .subscribe({
        next: (team) => {
          this.newTeamName = '';
          this.newTeamDescription = '';
          this.showCreateForm.set(false);
          this.toast.info(this.i18n.t('teamCreated'));
          this.teamContext.loadMyTeams().subscribe();
          void this.router.navigate(['/teams', team.id, 'board']);
        },
        error: () => {
          this.toast.error(this.i18n.t('genericError'));
        },
      });
  }

  roleLabel(role: TeamRole): string {
    if (role === 'Admin') return this.i18n.t('roleAdmin');
    if (role === 'Manager') return this.i18n.t('roleManager');
    return this.i18n.t('roleMember');
  }

  priorityBar(priority: TaskPriority): string {
    return PRIORITY_BAR[priority];
  }
}
