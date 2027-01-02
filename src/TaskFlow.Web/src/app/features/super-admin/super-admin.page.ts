import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  LucideEye,
  LucideMegaphone,
  LucideRefreshCw,
  LucideScrollText,
  LucideShieldAlert,
  LucideShieldCheck,
  LucideSparkles,
  LucideTrash,
  LucideUserCheck,
  LucideUserX,
  LucideUsers,
  LucideX,
} from '@lucide/angular';
import { finalize } from 'rxjs';
import { AdminApi } from '../../core/api/admin.api';
import {
  AdminTeam,
  AdminTeamDetail,
  AdminUser,
  AnnouncementAudience,
  AuditLogEntry,
  SystemAnnouncement,
} from '../../core/api/models';
import { AuthStore } from '../../core/auth/auth.store';
import { ApiError } from '../../core/http/api-error';
import { DateFmtPipe } from '../../core/i18n/date-fmt.pipe';
import { TranslationService } from '../../core/i18n/translation.service';
import { ToastService } from '../../core/toast/toast.service';
import { StaggerDirective } from '../../shared/motion/stagger.directive';
import { AppAvatar } from '../../shared/ui/avatar';
import { AppButton } from '../../shared/ui/button';
import { ConfirmDialogService } from '../../shared/ui/confirm-dialog';
import { AppEmptyState } from '../../shared/ui/empty-state';
import { AppPaginator } from '../../shared/ui/paginator';
import { AppSkeleton } from '../../shared/ui/skeleton';

type AdminTab = 'teams' | 'users' | 'audit' | 'announcements';

const AUDIT_ACTIONS = [
  'TeamCreated',
  'TeamDeleted',
  'TeamSuspended',
  'TeamReactivated',
  'TeamMemberAdded',
  'TeamMemberRemoved',
  'TeamRoleChanged',
  'UserRegistered',
  'UserDeactivated',
  'UserReactivated',
  'UserDeleted',
  'UserDeletedSelf',
  'AnnouncementBroadcast',
] as const;

const AUDIT_TARGET_TYPES = ['Team', 'User', 'Announcement'] as const;

@Component({
  selector: 'app-super-admin-page',
  imports: [
    FormsModule,
    StaggerDirective,
    AppAvatar,
    AppButton,
    AppPaginator,
    AppSkeleton,
    AppEmptyState,
    DateFmtPipe,
    LucideShieldCheck,
    LucideShieldAlert,
    LucideUsers,
    LucideScrollText,
    LucideMegaphone,
    LucideSparkles,
    LucideEye,
    LucideUserX,
    LucideUserCheck,
    LucideTrash,
    LucideX,
    LucideRefreshCw,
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
      <div class="flex items-center gap-1 mt-6 border-b border-line overflow-x-auto">
        <button
          type="button"
          class="tf-transition flex items-center gap-2 h-10 px-4 text-sm border-b-2 -mb-px whitespace-nowrap cursor-pointer"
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
          class="tf-transition flex items-center gap-2 h-10 px-4 text-sm border-b-2 -mb-px whitespace-nowrap cursor-pointer"
          [class.border-flow]="tab() === 'users'"
          [class.text-ink]="tab() === 'users'"
          [class.font-bold]="tab() === 'users'"
          [class.border-transparent]="tab() !== 'users'"
          [class.text-slate]="tab() !== 'users'"
          (click)="switchToUsers()"
        >
          <svg lucideUsers class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
          <span>{{ i18n.t('adminUsersTab') }}</span>
        </button>

        <button
          type="button"
          class="tf-transition flex items-center gap-2 h-10 px-4 text-sm border-b-2 -mb-px whitespace-nowrap cursor-pointer"
          [class.border-flow]="tab() === 'audit'"
          [class.text-ink]="tab() === 'audit'"
          [class.font-bold]="tab() === 'audit'"
          [class.border-transparent]="tab() !== 'audit'"
          [class.text-slate]="tab() !== 'audit'"
          (click)="switchToAudit()"
        >
          <svg lucideScrollText class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
          <span>{{ i18n.t('adminAuditTab') }}</span>
        </button>

        <button
          type="button"
          class="tf-transition flex items-center gap-2 h-10 px-4 text-sm border-b-2 -mb-px whitespace-nowrap cursor-pointer"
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

      <!-- Teams Metadata, Creator, Members & Suspension -->
      @if (tab() === 'teams') {
        <div class="mt-6 space-y-4">
          <div class="flex flex-wrap items-center gap-3">
            <input
              type="search"
              class="tf-transition h-9 px-3 rounded-[var(--radius-control)] bg-panel border border-line text-sm w-full sm:w-72 hover:border-slate/50"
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
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('createdBy') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('status') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('members') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('tasks') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('colJoined') }}</th>
                    <th class="text-end font-bold px-5 py-3"></th>
                  </tr>
                </thead>
                <tbody class="divide-y divide-line">
                  @for (team of filteredTeams(); track team.id) {
                    <tr [class.bg-sunk/30]="selectedTeamId() === team.id">
                      <td class="px-5 py-3.5">
                        <div class="font-bold"><bdi>{{ team.name }}</bdi></div>
                        @if (team.isSuspended && team.suspensionReason) {
                          <div class="text-xs text-heat mt-0.5"><bdi>{{ team.suspensionReason }}</bdi></div>
                        }
                      </td>
                      <td class="px-4 py-3.5">
                        @if (team.createdByName || team.createdByEmail) {
                          <div class="font-medium"><bdi>{{ team.createdByName || i18n.t('unknownUser') }}</bdi></div>
                          @if (team.createdByEmail) {
                            <div class="text-xs text-slate" dir="ltr"><bdi>{{ team.createdByEmail }}</bdi></div>
                          }
                        } @else {
                          <span class="text-slate text-xs">{{ i18n.t('unknownUser') }}</span>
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
                        <div class="inline-flex items-center justify-end gap-2">
                          <app-button
                            variant="quiet"
                            size="sm"
                            [busy]="loadingTeamDetail() && selectedTeamId() === team.id"
                            (click)="openTeamDetail(team.id)"
                          >
                            <svg lucideEye class="size-3.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                            <span>{{ i18n.t('viewDetails') }}</span>
                          </app-button>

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
                        </div>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

          <!-- Team Details & Member Roster -->
          @if (selectedTeamId()) {
            <div class="bg-panel border border-line rounded-2xl p-5">
              <div class="flex items-start justify-between gap-4">
                <div>
                  <h2 class="text-base font-bold flex items-center gap-2 flex-wrap">
                    <span>{{ i18n.t('teamDetailsTitle') }}</span>
                    @if (selectedTeamDetail(); as detail) {
                      <span class="text-slate font-normal">— <bdi>{{ detail.name }}</bdi></span>
                    }
                  </h2>
                  @if (selectedTeamDetail(); as detail) {
                    @if (detail.description) {
                      <p class="text-sm text-slate mt-1"><bdi>{{ detail.description }}</bdi></p>
                    }
                    <div class="flex flex-wrap items-center gap-x-5 gap-y-2 mt-3 text-xs text-slate">
                      <span>
                        <strong class="text-ink">{{ i18n.t('createdBy') }}:</strong>
                        @if (detail.createdByName || detail.createdByEmail) {
                          <bdi>{{ detail.createdByName || i18n.t('unknownUser') }}</bdi>
                          @if (detail.createdByEmail) {
                            (<span dir="ltr">{{ detail.createdByEmail }}</span>)
                          }
                        } @else {
                          {{ i18n.t('unknownUser') }}
                        }
                      </span>
                      <span>
                        <strong class="text-ink">{{ i18n.t('colJoined') }}:</strong>
                        {{ detail.createdAt | dateFmt }}
                      </span>
                      @if (detail.isSuspended && detail.suspendedByName) {
                        <span class="text-heat">
                          <strong>{{ i18n.t('suspendedBy') }}:</strong>
                          <bdi>{{ detail.suspendedByName }}</bdi>
                        </span>
                      }
                    </div>
                  }
                </div>
                <button
                  type="button"
                  class="tf-transition size-8 rounded-lg grid place-items-center text-slate hover:text-ink hover:bg-sunk cursor-pointer"
                  [attr.aria-label]="i18n.t('close')"
                  (click)="closeTeamDetail()"
                >
                  <svg lucideX class="size-4" [strokeWidth]="2" aria-hidden="true"></svg>
                </button>
              </div>

              <div class="mt-5">
                <h3 class="text-sm font-bold mb-3">
                  {{ i18n.t('teamMembersList') }}
                  @if (selectedTeamDetail(); as detail) {
                    <span class="text-slate font-normal num">({{ i18n.formatNumber(detail.members.length) }})</span>
                  }
                </h3>

                @if (loadingTeamDetail()) {
                  <app-skeleton kind="list" />
                } @else if (selectedTeamDetail(); as detail) {
                  @if (detail.members.length === 0) {
                    <app-empty-state [message]="i18n.t('noMembersYet')" />
                  } @else {
                    <div class="border border-line rounded-xl overflow-x-auto">
                      <table class="w-full text-sm">
                        <thead class="bg-sunk/60 text-slate text-xs">
                          <tr>
                            <th class="text-start font-bold px-4 py-2.5">{{ i18n.t('colName') }}</th>
                            <th class="text-start font-bold px-4 py-2.5">{{ i18n.t('colRole') }}</th>
                            <th class="text-start font-bold px-4 py-2.5">{{ i18n.t('status') }}</th>
                            <th class="text-start font-bold px-4 py-2.5">{{ i18n.t('colJoined') }}</th>
                          </tr>
                        </thead>
                        <tbody class="divide-y divide-line">
                          @for (member of detail.members; track member.userId) {
                            <tr>
                              <td class="px-4 py-3">
                                <div class="flex items-center gap-2.5">
                                  <app-avatar [name]="member.fullName" [avatarUrl]="member.avatarUrl" size="md" />
                                  <div>
                                    <div class="font-bold flex items-center gap-1.5 flex-wrap">
                                      <bdi>{{ member.fullName }}</bdi>
                                      @if (member.isSuperAdmin) {
                                        <span class="px-1.5 py-0.5 rounded text-[10px] font-bold bg-flow/15 text-flow">
                                          {{ i18n.t('superAdminBadge') }}
                                        </span>
                                      }
                                    </div>
                                    <div class="text-xs text-slate" dir="ltr">{{ member.email }}</div>
                                  </div>
                                </div>
                              </td>
                              <td class="px-4 py-3">
                                <span class="px-2 py-0.5 rounded bg-sunk text-xs font-bold">
                                  {{ roleLabel(member.role) }}
                                </span>
                              </td>
                              <td class="px-4 py-3">
                                @if (member.isActive) {
                                  <span class="inline-flex items-center h-6 px-2 rounded-full text-xs font-bold bg-flow/15 text-flow">
                                    {{ i18n.t('active') }}
                                  </span>
                                } @else {
                                  <span class="inline-flex items-center h-6 px-2 rounded-full text-xs font-bold bg-heat-soft text-heat">
                                    {{ i18n.t('deactivated') }}
                                  </span>
                                }
                              </td>
                              <td class="px-4 py-3 text-slate text-xs whitespace-nowrap">
                                {{ member.joinedAt | dateFmt }}
                              </td>
                            </tr>
                          }
                        </tbody>
                      </table>
                    </div>
                  }
                }
              </div>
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

      <!-- Users Management -->
      @if (tab() === 'users') {
        <div class="mt-6 space-y-4">
          <div class="flex flex-wrap items-center gap-3">
            <input
              type="search"
              class="tf-transition h-9 px-3 rounded-[var(--radius-control)] bg-panel border border-line text-sm w-full sm:w-72 hover:border-slate/50"
              [placeholder]="i18n.t('searchUsers')"
              [ngModel]="userSearch()"
              (ngModelChange)="onUserSearchChange($event)"
            />
            <select
              class="tf-transition h-9 px-3 rounded-[var(--radius-control)] bg-panel border border-line text-sm hover:border-slate/50"
              [ngModel]="userStatusFilter()"
              (ngModelChange)="onUserStatusFilterChange($event)"
            >
              <option value="all">{{ i18n.t('filterAll') }}</option>
              <option value="active">{{ i18n.t('active') }}</option>
              <option value="inactive">{{ i18n.t('deactivated') }}</option>
            </select>
            <app-button variant="quiet" size="sm" [busy]="loadingUsers()" (click)="loadUsers()">
              <svg lucideRefreshCw class="size-3.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
              <span>{{ i18n.t('refresh') }}</span>
            </app-button>
          </div>

          @if (loadingUsers()) {
            <app-skeleton kind="list" />
          } @else if (users().length === 0) {
            <app-empty-state [message]="i18n.t('noUsersMatchFilter')" />
          } @else {
            <div class="bg-panel border border-line rounded-2xl overflow-x-auto">
              <table class="w-full text-sm">
                <thead class="bg-sunk/60 text-slate text-xs">
                  <tr>
                    <th class="text-start font-bold px-5 py-3">{{ i18n.t('colName') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('authMethod') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('status') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('teamsCountLabel') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('createdTeamsLabel') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('colJoined') }}</th>
                    <th class="text-end font-bold px-5 py-3"></th>
                  </tr>
                </thead>
                <tbody class="divide-y divide-line">
                  @for (user of users(); track user.id) {
                    <tr>
                      <td class="px-5 py-3.5">
                        <div class="flex items-center gap-2.5">
                          <app-avatar [name]="user.fullName" [avatarUrl]="user.avatarUrl" size="md" />
                          <div>
                            <div class="font-bold flex items-center gap-1.5 flex-wrap">
                              <bdi>{{ user.fullName }}</bdi>
                              @if (user.isSuperAdmin) {
                                <span class="px-1.5 py-0.5 rounded text-[10px] font-bold bg-flow/15 text-flow">
                                  {{ i18n.t('superAdminBadge') }}
                                </span>
                              }
                              @if (user.id === currentUserId()) {
                                <span class="px-1.5 py-0.5 rounded text-[10px] font-bold bg-sunk text-slate">
                                  {{ i18n.t('youBadge') }}
                                </span>
                              }
                            </div>
                            <div class="text-xs text-slate" dir="ltr">{{ user.email }}</div>
                          </div>
                        </div>
                      </td>
                      <td class="px-4 py-3.5 text-xs text-slate whitespace-nowrap">
                        {{ authLabel(user) }}
                      </td>
                      <td class="px-4 py-3.5">
                        @if (user.isActive) {
                          <span class="inline-flex items-center h-6 px-2.5 rounded-full text-xs font-bold bg-flow/15 text-flow">
                            {{ i18n.t('active') }}
                          </span>
                        } @else {
                          <span class="inline-flex items-center h-6 px-2.5 rounded-full text-xs font-bold bg-heat-soft text-heat">
                            {{ i18n.t('deactivated') }}
                          </span>
                        }
                      </td>
                      <td class="px-4 py-3.5 num">{{ i18n.formatNumber(user.teamCount) }}</td>
                      <td class="px-4 py-3.5 num">{{ i18n.formatNumber(user.createdTeamsCount) }}</td>
                      <td class="px-4 py-3.5 text-slate text-xs whitespace-nowrap">
                        {{ user.createdAt | dateFmt }}
                      </td>
                      <td class="px-5 py-3.5 text-end">
                        @if (!user.isSuperAdmin && user.id !== currentUserId()) {
                          <div class="inline-flex items-center justify-end gap-2">
                            @if (user.isActive) {
                              <app-button
                                variant="quiet"
                                size="sm"
                                [busy]="busyUserId() === user.id"
                                (click)="onToggleUserActive(user, false)"
                              >
                                <svg lucideUserX class="size-3.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                                <span>{{ i18n.t('deactivateUser') }}</span>
                              </app-button>
                            } @else {
                              <app-button
                                variant="quiet"
                                size="sm"
                                [busy]="busyUserId() === user.id"
                                (click)="onToggleUserActive(user, true)"
                              >
                                <svg lucideUserCheck class="size-3.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                                <span>{{ i18n.t('reactivateUser') }}</span>
                              </app-button>
                            }

                            <app-button
                              variant="danger"
                              size="sm"
                              [busy]="busyUserId() === user.id"
                              (click)="onDeleteUser(user)"
                            >
                              <svg lucideTrash class="size-3.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                              <span>{{ i18n.t('deleteUser') }}</span>
                            </app-button>
                          </div>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>

            <app-paginator
              [pageNumber]="userPage()"
              [pageSize]="userPageSize()"
              [totalCount]="userTotal()"
              [hasPreviousPage]="userPage() > 1"
              [hasNextPage]="userPage() * userPageSize() < userTotal()"
              (pageChange)="onUserPageChange($event)"
              (pageSizeChange)="onUserPageSizeChange($event)"
            />
          }
        </div>
      }

      <!-- System Audit Log -->
      @if (tab() === 'audit') {
        <div class="mt-6 space-y-4">
          <div class="flex flex-wrap items-center gap-3">
            <input
              type="search"
              class="tf-transition h-9 px-3 rounded-[var(--radius-control)] bg-panel border border-line text-sm w-full sm:w-72 hover:border-slate/50"
              [placeholder]="i18n.t('searchAuditLogs')"
              [ngModel]="auditSearch()"
              (ngModelChange)="onAuditSearchChange($event)"
            />
            <select
              class="tf-transition h-9 px-3 rounded-[var(--radius-control)] bg-panel border border-line text-sm hover:border-slate/50"
              [ngModel]="auditActionFilter()"
              (ngModelChange)="onAuditActionFilterChange($event)"
            >
              <option value="">{{ i18n.t('allActions') }}</option>
              @for (action of auditActions; track action) {
                <option [value]="action">{{ actionLabel(action) }}</option>
              }
            </select>
            <select
              class="tf-transition h-9 px-3 rounded-[var(--radius-control)] bg-panel border border-line text-sm hover:border-slate/50"
              [ngModel]="auditTargetFilter()"
              (ngModelChange)="onAuditTargetFilterChange($event)"
            >
              <option value="">{{ i18n.t('allTargets') }}</option>
              @for (target of auditTargetTypes; track target) {
                <option [value]="target">{{ targetLabel(target) }}</option>
              }
            </select>
            <app-button variant="quiet" size="sm" [busy]="loadingAudit()" (click)="loadAuditLogs()">
              <svg lucideRefreshCw class="size-3.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
              <span>{{ i18n.t('refresh') }}</span>
            </app-button>
          </div>

          @if (loadingAudit()) {
            <app-skeleton kind="list" />
          } @else if (auditLogs().length === 0) {
            <app-empty-state [message]="i18n.t('noAuditLogsYet')" />
          } @else {
            <div class="bg-panel border border-line rounded-2xl overflow-x-auto">
              <table class="w-full text-sm">
                <thead class="bg-sunk/60 text-slate text-xs">
                  <tr>
                    <th class="text-start font-bold px-5 py-3">{{ i18n.t('colTimestamp') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('colAction') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('colActor') }}</th>
                    <th class="text-start font-bold px-4 py-3">{{ i18n.t('colTarget') }}</th>
                    <th class="text-start font-bold px-5 py-3">{{ i18n.t('colDetails') }}</th>
                  </tr>
                </thead>
                <tbody class="divide-y divide-line">
                  @for (log of auditLogs(); track log.id) {
                    <tr>
                      <td class="px-5 py-3 text-slate text-xs whitespace-nowrap">
                        {{ log.createdAt | dateFmt }}
                      </td>
                      <td class="px-4 py-3 whitespace-nowrap">
                        <span [class]="actionBadgeClass(log.action)">
                          {{ actionLabel(log.action) }}
                        </span>
                      </td>
                      <td class="px-4 py-3">
                        <div class="font-medium"><bdi>{{ log.actorName }}</bdi></div>
                        @if (log.actorEmail) {
                          <div class="text-xs text-slate" dir="ltr">{{ log.actorEmail }}</div>
                        }
                      </td>
                      <td class="px-4 py-3">
                        <div class="flex items-center gap-1.5 flex-wrap">
                          <span class="px-1.5 py-0.5 rounded bg-sunk text-[11px] font-bold text-slate">
                            {{ targetLabel(log.targetType) }}
                          </span>
                          @if (log.targetLabel) {
                            <span class="font-medium"><bdi>{{ log.targetLabel }}</bdi></span>
                          }
                        </div>
                      </td>
                      <td class="px-5 py-3 text-xs text-slate max-w-xs">
                        @if (log.details) {
                          <bdi>{{ log.details }}</bdi>
                        } @else {
                          <span>—</span>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>

            <app-paginator
              [pageNumber]="auditPage()"
              [pageSize]="auditPageSize()"
              [totalCount]="auditTotal()"
              [hasPreviousPage]="auditPage() > 1"
              [hasNextPage]="auditPage() * auditPageSize() < auditTotal()"
              (pageChange)="onAuditPageChange($event)"
              (pageSizeChange)="onAuditPageSizeChange($event)"
            />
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
  private readonly auth = inject(AuthStore);
  private readonly toast = inject(ToastService);
  private readonly confirm = inject(ConfirmDialogService);
  protected readonly i18n = inject(TranslationService);

  protected readonly auditActions = AUDIT_ACTIONS;
  protected readonly auditTargetTypes = AUDIT_TARGET_TYPES;

  protected readonly currentUserId = computed(() => this.auth.user()?.id ?? null);
  protected readonly tab = signal<AdminTab>('teams');

  // Teams state
  protected readonly teams = signal<AdminTeam[]>([]);
  protected readonly loadingTeams = signal(true);
  protected readonly search = signal('');
  protected readonly statusFilter = signal<'all' | 'active' | 'suspended'>('all');
  protected readonly busyTeamId = signal<string | null>(null);
  protected readonly suspendTarget = signal<AdminTeam | null>(null);
  protected suspendReason = '';
  protected readonly selectedTeamId = signal<string | null>(null);
  protected readonly selectedTeamDetail = signal<AdminTeamDetail | null>(null);
  protected readonly loadingTeamDetail = signal(false);

  // Users state
  protected readonly users = signal<AdminUser[]>([]);
  protected readonly loadingUsers = signal(false);
  protected readonly usersLoaded = signal(false);
  protected readonly userSearch = signal('');
  protected readonly userStatusFilter = signal<'all' | 'active' | 'inactive'>('all');
  protected readonly userPage = signal(1);
  protected readonly userPageSize = signal(20);
  protected readonly userTotal = signal(0);
  protected readonly busyUserId = signal<string | null>(null);

  // Audit logs state
  protected readonly auditLogs = signal<AuditLogEntry[]>([]);
  protected readonly loadingAudit = signal(false);
  protected readonly auditStale = signal(true);
  protected readonly auditSearch = signal('');
  protected readonly auditActionFilter = signal('');
  protected readonly auditTargetFilter = signal('');
  protected readonly auditPage = signal(1);
  protected readonly auditPageSize = signal(20);
  protected readonly auditTotal = signal(0);

  // Announcements state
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
      if (q) {
        const matchesName = t.name.toLowerCase().includes(q);
        const matchesCreator = (t.createdByName ?? '').toLowerCase().includes(q);
        const matchesEmail = (t.createdByEmail ?? '').toLowerCase().includes(q);
        if (!matchesName && !matchesCreator && !matchesEmail) return false;
      }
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

  protected openTeamDetail(teamId: string): void {
    if (this.selectedTeamId() === teamId && this.selectedTeamDetail()) {
      this.closeTeamDetail();
      return;
    }

    this.selectedTeamId.set(teamId);
    this.selectedTeamDetail.set(null);
    this.loadingTeamDetail.set(true);
    this.adminApi
      .getTeamDetail(teamId)
      .pipe(finalize(() => this.loadingTeamDetail.set(false)))
      .subscribe({
        next: (detail) => this.selectedTeamDetail.set(detail),
        error: (err: unknown) => {
          this.selectedTeamId.set(null);
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  protected closeTeamDetail(): void {
    this.selectedTeamId.set(null);
    this.selectedTeamDetail.set(null);
  }

  protected switchToUsers(): void {
    this.tab.set('users');
    if (!this.usersLoaded()) {
      this.loadUsers();
    }
  }

  protected loadUsers(): void {
    this.loadingUsers.set(true);
    const filter = this.userStatusFilter();
    this.adminApi
      .getUsers({
        search: this.userSearch(),
        isActive: filter === 'all' ? undefined : filter === 'active',
        page: this.userPage(),
        pageSize: this.userPageSize(),
      })
      .pipe(finalize(() => this.loadingUsers.set(false)))
      .subscribe({
        next: (res) => {
          this.users.set(res.items);
          this.userTotal.set(res.totalCount);
          this.usersLoaded.set(true);
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  protected onUserSearchChange(value: string): void {
    this.userSearch.set(value);
    this.userPage.set(1);
    this.loadUsers();
  }

  protected onUserStatusFilterChange(value: 'all' | 'active' | 'inactive'): void {
    this.userStatusFilter.set(value);
    this.userPage.set(1);
    this.loadUsers();
  }

  protected onUserPageChange(page: number): void {
    this.userPage.set(page);
    this.loadUsers();
  }

  protected onUserPageSizeChange(size: number): void {
    this.userPageSize.set(size);
    this.userPage.set(1);
    this.loadUsers();
  }

  protected async onToggleUserActive(user: AdminUser, isActive: boolean): Promise<void> {
    const ok = await this.confirm.confirm(
      isActive
        ? {
            title: this.i18n.dict().reactivateUserTitle(user.fullName),
            confirmLabel: this.i18n.t('reactivateUser'),
          }
        : {
            title: this.i18n.dict().deactivateUserTitle(user.fullName),
            body: this.i18n.t('deactivateUserBody'),
            confirmLabel: this.i18n.t('deactivateUser'),
            danger: true,
          },
    );
    if (!ok) return;

    this.busyUserId.set(user.id);
    this.adminApi
      .setUserActive(user.id, isActive)
      .pipe(finalize(() => this.busyUserId.set(null)))
      .subscribe({
        next: (updated) => {
          this.users.update((list) => list.map((u) => (u.id === updated.id ? updated : u)));
          this.auditStale.set(true);
          this.refreshOpenTeamDetailIfLoaded();
          this.toast.info(
            isActive ? this.i18n.t('userReactivatedToast') : this.i18n.t('userDeactivatedToast'),
          );
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  protected async onDeleteUser(user: AdminUser): Promise<void> {
    const ok = await this.confirm.confirm({
      title: this.i18n.dict().deleteUserTitle(user.fullName),
      body: this.i18n.t('deleteUserBody'),
      confirmLabel: this.i18n.t('deleteUser'),
      danger: true,
    });
    if (!ok) return;

    this.busyUserId.set(user.id);
    this.adminApi
      .deleteUser(user.id)
      .pipe(finalize(() => this.busyUserId.set(null)))
      .subscribe({
        next: () => {
          this.auditStale.set(true);
          this.loadUsers();
          this.loadTeams();
          this.refreshOpenTeamDetailIfLoaded();
          this.toast.info(this.i18n.t('userDeletedToast'));
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  protected switchToAudit(): void {
    this.tab.set('audit');
    if (this.auditStale()) {
      this.loadAuditLogs();
    }
  }

  protected loadAuditLogs(): void {
    this.loadingAudit.set(true);
    this.adminApi
      .getAuditLogs({
        action: this.auditActionFilter(),
        targetType: this.auditTargetFilter(),
        search: this.auditSearch(),
        page: this.auditPage(),
        pageSize: this.auditPageSize(),
      })
      .pipe(finalize(() => this.loadingAudit.set(false)))
      .subscribe({
        next: (res) => {
          this.auditLogs.set(res.items);
          this.auditTotal.set(res.totalCount);
          this.auditStale.set(false);
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  protected onAuditSearchChange(value: string): void {
    this.auditSearch.set(value);
    this.auditPage.set(1);
    this.loadAuditLogs();
  }

  protected onAuditActionFilterChange(value: string): void {
    this.auditActionFilter.set(value);
    this.auditPage.set(1);
    this.loadAuditLogs();
  }

  protected onAuditTargetFilterChange(value: string): void {
    this.auditTargetFilter.set(value);
    this.auditPage.set(1);
    this.loadAuditLogs();
  }

  protected onAuditPageChange(page: number): void {
    this.auditPage.set(page);
    this.loadAuditLogs();
  }

  protected onAuditPageSizeChange(size: number): void {
    this.auditPageSize.set(size);
    this.auditPage.set(1);
    this.loadAuditLogs();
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
          this.auditStale.set(true);
          this.refreshOpenTeamDetailIfLoaded();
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
          this.auditStale.set(true);
          this.refreshOpenTeamDetailIfLoaded();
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
          this.auditStale.set(true);
          this.toast.info(this.i18n.dict().announcementSent(created.recipientCount));
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  protected authLabel(user: AdminUser): string {
    if (user.hasPassword && user.hasGoogle) return this.i18n.t('authBoth');
    if (user.hasGoogle) return this.i18n.t('authGoogle');
    return this.i18n.t('authPassword');
  }

  protected roleLabel(role: string): string {
    if (role === 'Admin') return this.i18n.t('roleAdmin');
    if (role === 'Manager') return this.i18n.t('roleManager');
    return this.i18n.t('roleMember');
  }

  protected actionLabel(action: string): string {
    return this.i18n.dict().auditActionLabel(action);
  }

  protected targetLabel(targetType: string): string {
    return this.i18n.dict().auditTargetLabel(targetType);
  }

  protected actionBadgeClass(action: string): string {
    if (
      action === 'TeamSuspended' ||
      action === 'TeamDeleted' ||
      action === 'UserDeactivated' ||
      action === 'UserDeleted' ||
      action === 'UserDeletedSelf' ||
      action === 'TeamMemberRemoved'
    ) {
      return 'inline-flex items-center h-6 px-2 rounded-full text-xs font-bold bg-heat-soft text-heat';
    }
    if (
      action === 'TeamCreated' ||
      action === 'TeamReactivated' ||
      action === 'UserRegistered' ||
      action === 'UserReactivated'
    ) {
      return 'inline-flex items-center h-6 px-2 rounded-full text-xs font-bold bg-flow/15 text-flow';
    }
    return 'inline-flex items-center h-6 px-2 rounded-full text-xs font-bold bg-sunk text-ink';
  }

  private refreshOpenTeamDetailIfLoaded(): void {
    const id = this.selectedTeamId();
    if (!id) return;
    this.adminApi.getTeamDetail(id).subscribe({
      next: (detail) => this.selectedTeamDetail.set(detail),
      error: () => this.closeTeamDetail(),
    });
  }
}
