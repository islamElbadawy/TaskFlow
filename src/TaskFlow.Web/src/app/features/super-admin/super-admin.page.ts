import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LucideMegaphone, LucideShieldAlert, LucideShieldCheck, LucideSparkles } from '@lucide/angular';
import { finalize } from 'rxjs';
import { AdminApi } from '../../core/api/admin.api';
import {
  AdminTeam,
  AnnouncementAudience,
  SystemAnnouncement,
} from '../../core/api/models';
import { ApiError } from '../../core/http/api-error';
import { DateFmtPipe } from '../../core/i18n/date-fmt.pipe';
import { TranslationService } from '../../core/i18n/translation.service';
import { ToastService } from '../../core/toast/toast.service';
import { StaggerDirective } from '../../shared/motion/stagger.directive';
import { AppButton } from '../../shared/ui/button';
import { ConfirmDialogService } from '../../shared/ui/confirm-dialog';
import { AppEmptyState } from '../../shared/ui/empty-state';
import { AppSkeleton } from '../../shared/ui/skeleton';

type AdminTab = 'teams' | 'announcements';

@Component({
  selector: 'app-super-admin-page',
  imports: [
    FormsModule,
    StaggerDirective,
    AppButton,
    AppSkeleton,
    AppEmptyState,
    DateFmtPipe,
    LucideShieldCheck,
    LucideShieldAlert,
    LucideMegaphone,
    LucideSparkles,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section appStagger>
      <div class="flex items-start justify-between gap-4 flex-wrap">
        <div>
          <h1 class="display text-[28px] sm:text-[34px] leading-tight font-extrabold" tabindex="-1">
            {{ i18n.t('superAdminTitle') }}
          </h1>
          <p class="text-slate text-sm mt-1 max-w-2xl">
            {{ i18n.t('superAdminPrivacyNote') }}
          </p>
        </div>
      </div>

      <!-- Tabs -->
      <div class="flex items-center gap-1 mt-6 border-b border-line">
        <button
          type="button"
          class="tf-transition flex items-center gap-2 h-10 px-4 text-sm border-b-2 -mb-px cursor-pointer"
          [class.border-flow]="tab() === 'teams'"
          [class.text-ink]="tab() === 'teams'"
          [class.font-bold]="tab() === 'teams'"
          [class.border-transparent]="tab() !== 'teams'"
          [class.text-slate]="tab() !== 'teams'"
          (click)="tab.set('teams')"
        >
          <svg lucideShieldCheck class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
          <span>{{ i18n.t('adminTeamsTab') }}</span>
        </button>

        <button
          type="button"
          class="tf-transition flex items-center gap-2 h-10 px-4 text-sm border-b-2 -mb-px cursor-pointer"
          [class.border-flow]="tab() === 'announcements'"
          [class.text-ink]="tab() === 'announcements'"
          [class.font-bold]="tab() === 'announcements'"
          [class.border-transparent]="tab() !== 'announcements'"
          [class.text-slate]="tab() !== 'announcements'"
          (click)="switchToAnnouncements()"
        >
          <svg lucideMegaphone class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
          <span>{{ i18n.t('adminAnnouncementsTab') }}</span>
        </button>
      </div>

      <!-- Teams Metadata & Suspension -->
      @if (tab() === 'teams') {
        <div class="mt-6 space-y-4">
          <div class="flex flex-wrap items-center gap-3">
            <input
              type="search"
              class="tf-transition h-9 px-3 rounded-[var(--radius-control)] bg-panel border border-line text-sm w-full sm:w-64 hover:border-slate/50"
              [placeholder]="i18n.t('searchTeams')"
              [ngModel]="search()"
              (ngModelChange)="search.set($event)"
            />
            <select
              class="tf-transition h-9 px-3 rounded-[var(--radius-control)] bg-panel border border-line text-sm hover:border-slate/50"
              [ngModel]="statusFilter()"
              (ngModelChange)="statusFilter.set($event)"
            >
              <option value="all">{{ i18n.t('filterAll') }}</option>
              <option value="active">{{ i18n.t('active') }}</option>
              <option value="suspended">{{ i18n.t('suspended') }}</option>
            </select>
          </div>

          @if (loadingTeams()) {
            <app-skeleton kind="list" />
          } @else if (filteredTeams().length === 0) {
            <app-empty-state [message]="i18n.t('noTeamsMatchFilter')" />
          } @else {
            <div class="bg-panel border border-line rounded-2xl overflow-x-auto">
              <table class="w-full text-sm">
                <thead class="bg-sunk/60 text-slate text-xs">
                  <tr>
                    <th class="text-start font-bold px-5 py-3">{{ i18n.t('teamName') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('status') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('members') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('tasks') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('colJoined') }}</th>
                    <th class="text-end font-bold px-5 py-3"></th>
                  </tr>
                </thead>
                <tbody class="divide-y divide-line">
                  @for (team of filteredTeams(); track team.id) {
                    <tr>
                      <td class="px-5 py-3.5">
                        <div class="font-bold"><bdi>{{ team.name }}</bdi></div>
                        @if (team.isSuspended && team.suspensionReason) {
                          <div class="text-xs text-heat mt-0.5"><bdi>{{ team.suspensionReason }}</bdi></div>
                        }
                      </td>
                      <td class="px-4 py-3.5">
                        @if (team.isSuspended) {
                          <span class="inline-flex items-center gap-1 h-6 px-2.5 rounded-full text-xs font-bold bg-heat-soft text-heat">
                            <svg lucideShieldAlert class="size-3.5" [strokeWidth]="2" aria-hidden="true"></svg>
                            <span>{{ i18n.t('suspended') }}</span>
                          </span>
                        } @else {
                          <span class="inline-flex items-center h-6 px-2.5 rounded-full text-xs font-bold bg-flow/15 text-flow">
                            {{ i18n.t('active') }}
                          </span>
                        }
                      </td>
                      <td class="px-4 py-3.5 num">{{ i18n.formatNumber(team.memberCount) }}</td>
                      <td class="px-4 py-3.5 num">{{ i18n.formatNumber(team.taskCount) }}</td>
                      <td class="px-4 py-3.5 text-slate text-xs whitespace-nowrap">
                        {{ team.createdAt | dateFmt }}
                      </td>
                      <td class="px-5 py-3.5 text-end">
                        @if (team.isSuspended) {
                          <app-button
                            variant="quiet"
                            size="sm"
                            [busy]="busyTeamId() === team.id"
                            (click)="onReactivate(team)"
                          >
                            {{ i18n.t('reactivateTeam') }}
                          </app-button>
                        } @else {
                          <app-button
                            variant="danger"
                            size="sm"
                            [busy]="busyTeamId() === team.id"
                            (click)="openSuspend(team)"
                          >
                            {{ i18n.t('suspendTeam') }}
                          </app-button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          @if (suspendTarget(); as target) {
            <form
              class="bg-panel border border-heat/40 rounded-2xl p-5 max-w-xl"
              (submit)="onConfirmSuspend($event)"
            >
              <h2 class="text-base font-bold text-heat">
                {{ i18n.dict().suspendTeamTitle(target.name) }}
              </h2>
              <p class="text-xs text-slate mt-1">{{ i18n.t('suspendTeamBody') }}</p>
              <label class="block mt-4">
                <span class="block text-xs font-bold mb-1">{{ i18n.t('suspensionReasonLabel') }}</span>
                <input
                  type="text"
                  name="reason"
                  required
                  minlength="3"
                  maxlength="300"
                  class="tf-transition h-10 px-3 rounded-[var(--radius-control)] bg-paper border border-line text-sm w-full"
                  [(ngModel)]="suspendReason"
                />
              </label>
              <div class="mt-4 flex items-center gap-2">
                <app-button type="submit" variant="danger-solid" [busy]="busyTeamId() === target.id">
                  {{ i18n.t('suspendTeam') }}
                </app-button>
                <app-button variant="quiet" (click)="suspendTarget.set(null)">
                  {{ i18n.t('cancel') }}
                </app-button>
              </div>
            </form>
          }
        </div>
      }

      <!-- System Broadcast Announcements -->
      @if (tab() === 'announcements') {
        <div class="mt-6 grid lg:grid-cols-[400px_1fr] gap-6">
          <form
            class="bg-panel border border-line rounded-2xl p-5 h-fit space-y-4"
            (submit)="onSendAnnouncement($event)"
          >
            <div class="flex items-center justify-between gap-2 flex-wrap">
              <h2 class="text-base font-bold">{{ i18n.t('sendAnnouncement') }}</h2>
              <button
                type="button"
                class="tf-transition inline-flex items-center gap-1.5 h-8 px-2.5 rounded-lg text-xs font-bold text-flow bg-flow/10 hover:bg-flow/20 cursor-pointer"
                (click)="fillReleaseTemplate()"
              >
                <svg lucideSparkles class="size-3.5" [strokeWidth]="2" aria-hidden="true"></svg>
                <span>{{ i18n.t('loadReleaseTemplate') }}</span>
              </button>
            </div>

            <label class="block">
              <span class="block text-xs font-bold mb-1">{{ i18n.t('title') }}</span>
              <input
                type="text"
                name="annTitle"
                required
                maxlength="150"
                class="tf-transition h-10 px-3 rounded-[var(--radius-control)] bg-paper border border-line text-sm w-full"
                [(ngModel)]="annTitle"
              />
            </label>

            <label class="block">
              <span class="block text-xs font-bold mb-1">{{ i18n.t('announcementMessage') }}</span>
              <textarea
                name="annMessage"
                required
                rows="7"
                maxlength="1000"
                class="tf-transition px-3 py-2 rounded-[var(--radius-control)] bg-paper border border-line text-sm w-full resize-y"
                [(ngModel)]="annMessage"
              ></textarea>
            </label>

            <label class="block">
              <span class="block text-xs font-bold mb-1">{{ i18n.t('targetAudience') }}</span>
              <select
                name="audience"
                class="tf-transition h-10 px-3 rounded-[var(--radius-control)] bg-paper border border-line text-sm w-full"
                [(ngModel)]="annAudience"
              >
                <option value="AllActiveUsers">{{ i18n.t('audienceAllUsers') }}</option>
                <option value="TeamAdminsOnly">{{ i18n.t('audienceTeamAdmins') }}</option>
              </select>
            </label>

            <label class="flex items-center gap-2 text-sm cursor-pointer">
              <input
                type="checkbox"
                name="sendEmail"
                class="accent-[var(--color-flow)]"
                [(ngModel)]="annSendEmail"
              />
              <span>{{ i18n.t('alsoSendEmail') }}</span>
            </label>

            <app-button type="submit" [fullWidth]="true" [busy]="sendingAnnouncement()">
              {{ i18n.t('sendAnnouncement') }}
            </app-button>
          </form>

          <div class="bg-panel border border-line rounded-2xl p-5">
            <h2 class="text-base font-bold mb-4">{{ i18n.t('announcementHistory') }}</h2>

            @if (loadingAnnouncements()) {
              <app-skeleton kind="list" />
            } @else if (announcements().length === 0) {
              <app-empty-state [message]="i18n.t('noAnnouncementsYet')" />
            } @else {
              <ul class="divide-y divide-line">
                @for (a of announcements(); track a.id) {
                  <li class="py-4 first:pt-0 last:pb-0">
                    <div class="flex items-start justify-between gap-3">
                      <h3 class="font-bold text-sm"><bdi>{{ a.title }}</bdi></h3>
                      <span class="text-xs text-slate whitespace-nowrap">{{ a.createdAt | dateFmt }}</span>
                    </div>
                    <p class="text-slate text-sm mt-1 whitespace-pre-line"><bdi>{{ a.message }}</bdi></p>
                    <div class="flex flex-wrap items-center gap-2 mt-2 text-xs text-slate">
                      <span class="px-2 py-0.5 rounded bg-sunk font-medium">
                        {{ a.targetAudience === 'TeamAdminsOnly' ? i18n.t('audienceTeamAdmins') : i18n.t('audienceAllUsers') }}
                      </span>
                      <span class="num">{{ i18n.dict().recipientsCount(a.recipientCount) }}</span>
                      @if (a.sendEmail) {
                        <span class="px-2 py-0.5 rounded bg-flow/15 text-flow font-bold">Email</span>
                      }
                    </div>
                  </li>
                }
              </ul>
            }
          </div>
        </div>
      }
    </section>
  `,
})
export class SuperAdminPage {
  private readonly adminApi = inject(AdminApi);
  private readonly toast = inject(ToastService);
  private readonly confirm = inject(ConfirmDialogService);
  protected readonly i18n = inject(TranslationService);

  protected readonly tab = signal<AdminTab>('teams');
  protected readonly teams = signal<AdminTeam[]>([]);
  protected readonly loadingTeams = signal(true);
  protected readonly search = signal('');
  protected readonly statusFilter = signal<'all' | 'active' | 'suspended'>('all');
  protected readonly busyTeamId = signal<string | null>(null);
  protected readonly suspendTarget = signal<AdminTeam | null>(null);
  protected suspendReason = '';

  protected readonly announcements = signal<SystemAnnouncement[]>([]);
  protected readonly loadingAnnouncements = signal(false);
  protected readonly sendingAnnouncement = signal(false);
  protected annTitle = '';
  protected annMessage = '';
  protected annAudience: AnnouncementAudience = 'AllActiveUsers';
  protected annSendEmail = false;

  protected readonly filteredTeams = computed(() => {
    const q = this.search().trim().toLowerCase();
    const filter = this.statusFilter();
    return this.teams().filter((t) => {
      if (filter === 'active' && t.isSuspended) return false;
      if (filter === 'suspended' && !t.isSuspended) return false;
      if (q && !t.name.toLowerCase().includes(q)) return false;
      return true;
    });
  });

  constructor() {
    this.loadTeams();
  }

  protected loadTeams(): void {
    this.loadingTeams.set(true);
    this.adminApi
      .getTeams()
      .pipe(finalize(() => this.loadingTeams.set(false)))
      .subscribe({
        next: (list) => this.teams.set(list),
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  protected switchToAnnouncements(): void {
    this.tab.set('announcements');
    if (this.announcements().length === 0) {
      this.loadAnnouncements();
    }
  }

  protected loadAnnouncements(): void {
    this.loadingAnnouncements.set(true);
    this.adminApi
      .getAnnouncements()
      .pipe(finalize(() => this.loadingAnnouncements.set(false)))
      .subscribe({
        next: (list) => this.announcements.set(list),
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  protected openSuspend(team: AdminTeam): void {
    this.suspendTarget.set(team);
    this.suspendReason = '';
  }

  protected onConfirmSuspend(event: Event): void {
    event.preventDefault();
    const target = this.suspendTarget();
    const reason = this.suspendReason.trim();
    if (!target || reason.length < 3) return;

    this.busyTeamId.set(target.id);
    this.adminApi
      .setTeamSuspended(target.id, true, reason)
      .pipe(finalize(() => this.busyTeamId.set(null)))
      .subscribe({
        next: (updated) => {
          this.teams.update((list) => list.map((t) => (t.id === updated.id ? updated : t)));
          this.suspendTarget.set(null);
          this.toast.info(this.i18n.t('teamSuspendedToast'));
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  protected async onReactivate(team: AdminTeam): Promise<void> {
    const ok = await this.confirm.confirm({
      title: this.i18n.dict().reactivateTeamTitle(team.name),
      confirmLabel: this.i18n.t('reactivateTeam'),
    });
    if (!ok) return;

    this.busyTeamId.set(team.id);
    this.adminApi
      .setTeamSuspended(team.id, false)
      .pipe(finalize(() => this.busyTeamId.set(null)))
      .subscribe({
        next: (updated) => {
          this.teams.update((list) => list.map((t) => (t.id === updated.id ? updated : t)));
          this.toast.info(this.i18n.t('teamReactivatedToast'));
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  protected fillReleaseTemplate(): void {
    this.annTitle = this.i18n.t('releaseTemplateTitle');
    this.annMessage = this.i18n.t('releaseTemplateMessage');
    this.annAudience = 'AllActiveUsers';
    this.annSendEmail = true;
  }

  protected onSendAnnouncement(event: Event): void {
    event.preventDefault();
    const title = this.annTitle.trim();
    const message = this.annMessage.trim();
    if (!title || !message) return;

    this.sendingAnnouncement.set(true);
    this.adminApi
      .broadcastAnnouncement({
        title,
        message,
        targetAudience: this.annAudience,
        sendEmail: this.annSendEmail,
      })
      .pipe(finalize(() => this.sendingAnnouncement.set(false)))
      .subscribe({
        next: (created) => {
          this.announcements.update((list) => [created, ...list]);
          this.annTitle = '';
          this.annMessage = '';
          this.annSendEmail = false;
          this.toast.info(this.i18n.dict().announcementSent(created.recipientCount));
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }
}
