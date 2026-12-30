import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { LucideLogOut, LucideTrash2, LucideUserPlus } from '@lucide/angular';
import { finalize } from 'rxjs';
import { TEAM_ROLES, TeamMember, TeamRole } from '../../core/api/models';
import { TeamsApi } from '../../core/api/teams.api';
import { AuthStore } from '../../core/auth/auth.store';
import { canManageTeam, isLastActiveTeamAdmin } from '../../core/domain/permissions';
import { ApiError } from '../../core/http/api-error';
import { DateFmtPipe } from '../../core/i18n/date-fmt.pipe';
import { TranslationService } from '../../core/i18n/translation.service';
import { TeamContextStore } from '../../core/teams/team-context.store';
import { ToastService } from '../../core/toast/toast.service';
import { StaggerDirective } from '../../shared/motion/stagger.directive';
import { AppAvatar } from '../../shared/ui/avatar';
import { AppButton } from '../../shared/ui/button';
import { ConfirmDialogService } from '../../shared/ui/confirm-dialog';

@Component({
  selector: 'app-team-members-page',
  imports: [
    FormsModule,
    StaggerDirective,
    AppAvatar,
    AppButton,
    DateFmtPipe,
    LucideUserPlus,
    LucideTrash2,
    LucideLogOut,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section appStagger class="space-y-6">
      <!-- Add member (Admin only) -->
      @if (isAdmin()) {
        <form
          class="bg-panel border border-line rounded-2xl p-5"
          (submit)="onAddMember($event)"
        >
          <h2 class="text-base font-bold">{{ i18n.t('addMember') }}</h2>
          <p class="text-slate text-xs mt-1">{{ i18n.t('addMemberHint') }}</p>

          <div class="mt-4 flex flex-wrap items-end gap-3">
            <label class="flex-1 min-w-[220px]">
              <span class="block text-xs font-bold mb-1">{{ i18n.t('email') }}</span>
              <input
                type="email"
                dir="ltr"
                name="email"
                required
                class="tf-transition h-10 px-3 rounded-[var(--radius-control)] bg-paper border border-line text-sm w-full text-start hover:border-slate/50"
                [placeholder]="i18n.t('memberEmailPlaceholder')"
                [(ngModel)]="newMemberEmail"
              />
            </label>

            <label class="w-36">
              <span class="block text-xs font-bold mb-1">{{ i18n.t('colRole') }}</span>
              <select
                name="role"
                class="tf-transition h-10 px-3 rounded-[var(--radius-control)] bg-paper border border-line text-sm w-full hover:border-slate/50"
                [(ngModel)]="newMemberRole"
              >
                @for (r of roles; track r) {
                  <option [value]="r">{{ roleLabel(r) }}</option>
                }
              </select>
            </label>

            <app-button type="submit" [busy]="addingMember()">
              <svg lucideUserPlus class="size-4" [strokeWidth]="2" aria-hidden="true"></svg>
              <span>{{ i18n.t('addMember') }}</span>
            </app-button>
          </div>
          @if (addError(); as err) {
            <p class="text-heat text-[13px] mt-2">{{ err }}</p>
          }
        </form>
      }

      <!-- Members table -->
      <div class="bg-panel border border-line rounded-2xl overflow-hidden">
        <div class="px-5 py-4 border-b border-line flex items-center justify-between gap-3 flex-wrap">
          <h2 class="text-base font-bold">{{ i18n.t('members') }}</h2>
          <app-button
            variant="quiet"
            [disabled]="!canLeaveSelf()"
            [title]="!canLeaveSelf() ? i18n.t('lastTeamAdminRule') : ''"
            [busy]="leaving()"
            (click)="onLeaveTeam()"
          >
            <svg lucideLogOut class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
            <span>{{ i18n.t('leaveTeam') }}</span>
          </app-button>
        </div>

        <div class="overflow-x-auto">
          <table class="w-full text-sm">
            <thead class="bg-sunk/60 text-slate text-xs">
              <tr>
                <th class="text-start font-bold px-5 py-3">{{ i18n.t('colName') }}</th>
                <th class="text-start font-bold px-4 py-3">{{ i18n.t('email') }}</th>
                <th class="text-start font-bold px-4 py-3">{{ i18n.t('colRole') }}</th>
                <th class="text-start font-bold px-4 py-3">{{ i18n.t('colJoined') }}</th>
                @if (isAdmin()) {
                  <th class="text-end font-bold px-5 py-3"></th>
                }
              </tr>
            </thead>
            <tbody class="divide-y divide-line">
              @for (m of members(); track m.userId) {
                <tr class="hover:bg-ink/[.02]">
                  <td class="px-5 py-3.5">
                    <div class="flex items-center gap-2.5">
                      <app-avatar [name]="m.fullName" [avatarUrl]="m.avatarUrl" size="md" />
                      <div class="min-w-0">
                        <div class="font-bold truncate">
                          <bdi>{{ m.fullName }}</bdi>
                          @if (m.userId === currentUserId()) {
                            <span class="text-xs font-normal text-slate ms-1">({{ i18n.t('you') }})</span>
                          }
                        </div>
                        @if (!m.isActive) {
                          <span class="text-xs text-heat">{{ i18n.t('deactivated') }}</span>
                        }
                      </div>
                    </div>
                  </td>
                  <td class="px-4 py-3.5 text-slate" dir="ltr">
                    <span class="block text-start">{{ m.email }}</span>
                  </td>
                  <td class="px-4 py-3.5">
                    @if (isAdmin()) {
                      <select
                        class="tf-transition h-8 px-2.5 rounded-[var(--radius-control)] bg-paper border border-line text-xs font-bold disabled:opacity-50"
                        [value]="m.role"
                        [disabled]="isLastAdmin(m) || busyMemberId() === m.userId"
                        [title]="isLastAdmin(m) ? i18n.t('lastTeamAdminRule') : ''"
                        (change)="onChangeRole(m, $event)"
                      >
                        @for (r of roles; track r) {
                          <option [value]="r" [selected]="m.role === r">{{ roleLabel(r) }}</option>
                        }
                      </select>
                    } @else {
                      <span
                        class="inline-flex items-center h-6 px-2.5 rounded-full text-xs font-bold"
                        [class.bg-flow/15]="m.role === 'Admin'"
                        [class.text-flow]="m.role === 'Admin'"
                        [class.bg-amber/15]="m.role === 'Manager'"
                        [class.text-amber]="m.role === 'Manager'"
                        [class.bg-sunk]="m.role === 'Member'"
                        [class.text-slate]="m.role === 'Member'"
                      >
                        {{ roleLabel(m.role) }}
                      </span>
                    }
                  </td>
                  <td class="px-4 py-3.5 text-slate text-xs whitespace-nowrap">
                    {{ m.joinedAt | dateFmt }}
                  </td>
                  @if (isAdmin()) {
                    <td class="px-5 py-3.5 text-end">
                      <button
                        type="button"
                        class="tf-transition inline-flex items-center justify-center size-8 rounded-[var(--radius-control)] text-slate hover:text-heat hover:bg-heat/10 disabled:opacity-35 disabled:pointer-events-none cursor-pointer"
                        [disabled]="isLastAdmin(m) || busyMemberId() === m.userId"
                        [title]="isLastAdmin(m) ? i18n.t('lastTeamAdminRule') : i18n.t('removeMember')"
                        [attr.aria-label]="i18n.t('removeMember') + ' ' + m.fullName"
                        (click)="onRemoveMember(m)"
                      >
                        <svg lucideTrash2 class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
                      </button>
                    </td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>

      <!-- Team settings (Admin only) -->
      @if (isAdmin()) {
        <div class="grid gap-6 md:grid-cols-[1fr_320px]">
          <form
            class="bg-panel border border-line rounded-2xl p-5"
            (submit)="onUpdateTeam($event)"
          >
            <h2 class="text-base font-bold">{{ i18n.t('teamSettings') }}</h2>

            <div class="mt-4 space-y-4">
              <label class="block">
                <span class="block text-xs font-bold mb-1">{{ i18n.t('teamName') }}</span>
                <input
                  type="text"
                  name="teamName"
                  required
                  maxlength="120"
                  class="tf-transition h-10 px-3 rounded-[var(--radius-control)] bg-paper border border-line text-sm w-full hover:border-slate/50"
                  [(ngModel)]="editName"
                />
              </label>

              <label class="block">
                <span class="block text-xs font-bold mb-1">{{ i18n.t('teamDescription') }}</span>
                <textarea
                  name="teamDesc"
                  rows="3"
                  maxlength="500"
                  class="tf-transition px-3 py-2 rounded-[var(--radius-control)] bg-paper border border-line text-sm w-full resize-y hover:border-slate/50"
                  [(ngModel)]="editDescription"
                ></textarea>
              </label>
            </div>

            <div class="mt-5">
              <app-button type="submit" [busy]="savingTeam()">{{ i18n.t('saveChanges') }}</app-button>
            </div>
          </form>

          <div class="bg-panel border border-heat/35 rounded-2xl p-5 h-fit">
            <h2 class="text-base font-bold text-heat">{{ i18n.t('dangerZone') }}</h2>
            <p class="text-slate text-xs mt-2">{{ i18n.t('deleteTeamBody') }}</p>
            <app-button
              variant="danger"
              class="mt-4"
              [busy]="deletingTeam()"
              (click)="onDeleteTeam()"
            >
              {{ i18n.t('deleteTeam') }}
            </app-button>
          </div>
        </div>
      }
    </section>
  `,
})
export class TeamMembersPage {
  private readonly teamsApi = inject(TeamsApi);
  private readonly teamContext = inject(TeamContextStore);
  private readonly auth = inject(AuthStore);
  private readonly toast = inject(ToastService);
  private readonly confirm = inject(ConfirmDialogService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(TranslationService);

  protected readonly roles = TEAM_ROLES;
  protected readonly members = this.teamContext.members;
  protected readonly currentUserId = computed(() => this.auth.user()?.id ?? null);
  protected readonly isAdmin = computed(() => canManageTeam(this.teamContext.myRole()));

  protected readonly addingMember = signal(false);
  protected readonly addError = signal<string | null>(null);
  protected readonly busyMemberId = signal<string | null>(null);
  protected readonly savingTeam = signal(false);
  protected readonly deletingTeam = signal(false);
  protected readonly leaving = signal(false);

  protected newMemberEmail = '';
  protected newMemberRole: TeamRole = 'Member';
  protected editName = '';
  protected editDescription = '';

  protected readonly canLeaveSelf = computed(() => {
    const uid = this.currentUserId();
    const me = this.members().find((m) => m.userId === uid);
    if (!me) return false;
    return !this.isLastAdmin(me);
  });

  constructor() {
    effect(() => {
      const team = this.teamContext.activeTeam();
      if (team) {
        this.editName = team.name;
        this.editDescription = team.description;
      }
    });
  }

  isLastAdmin(member: TeamMember): boolean {
    return isLastActiveTeamAdmin(member, this.members());
  }

  roleLabel(role: TeamRole): string {
    if (role === 'Admin') return this.i18n.t('roleAdmin');
    if (role === 'Manager') return this.i18n.t('roleManager');
    return this.i18n.t('roleMember');
  }

  onAddMember(event: Event): void {
    event.preventDefault();
    const teamId = this.teamContext.activeTeamId();
    const email = this.newMemberEmail.trim();
    if (!teamId || !email) return;

    this.addingMember.set(true);
    this.addError.set(null);

    this.teamsApi
      .addMember(teamId, { email, role: this.newMemberRole })
      .pipe(finalize(() => this.addingMember.set(false)))
      .subscribe({
        next: () => {
          this.newMemberEmail = '';
          this.newMemberRole = 'Member';
          this.teamContext.refreshMembers(teamId);
          this.teamContext.refreshActiveTeam();
          this.toast.info(this.i18n.t('memberAdded'));
        },
        error: (err: unknown) => {
          this.addError.set(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  async onChangeRole(member: TeamMember, event: Event): Promise<void> {
    const select = event.target as HTMLSelectElement;
    const nextRole = select.value as TeamRole;
    const teamId = this.teamContext.activeTeamId();
    if (!teamId || member.role === nextRole) return;

    const ok = await this.confirm.confirm({
      title: this.i18n.dict().roleChangeTitle(member.fullName, this.roleLabel(nextRole)),
      body: this.i18n.t('roleChangeBody'),
      confirmLabel: this.i18n.t('changeRole'),
    });
    if (!ok) {
      select.value = member.role;
      return;
    }

    this.busyMemberId.set(member.userId);
    this.teamsApi
      .updateMemberRole(teamId, member.userId, nextRole)
      .pipe(finalize(() => this.busyMemberId.set(null)))
      .subscribe({
        next: () => {
          this.teamContext.refreshMembers(teamId);
          if (member.userId === this.currentUserId()) {
            this.teamContext.refreshActiveTeam();
          }
          this.toast.info(this.i18n.t('roleChanged'));
        },
        error: (err: unknown) => {
          select.value = member.role;
          this.teamContext.refreshMembers(teamId);
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  async onRemoveMember(member: TeamMember): Promise<void> {
    const teamId = this.teamContext.activeTeamId();
    if (!teamId) return;

    const ok = await this.confirm.confirm({
      title: this.i18n.dict().removeMemberTitle(member.fullName),
      body: this.i18n.t('removeMemberBody'),
      confirmLabel: this.i18n.t('removeMember'),
      danger: true,
    });
    if (!ok) return;

    this.busyMemberId.set(member.userId);
    this.teamsApi
      .removeMember(teamId, member.userId)
      .pipe(finalize(() => this.busyMemberId.set(null)))
      .subscribe({
        next: () => {
          if (member.userId === this.currentUserId()) {
            this.toast.info(this.i18n.t('leftTeam'));
            this.teamContext.loadMyTeams().subscribe();
            void this.router.navigate(['/dashboard']);
          } else {
            this.teamContext.refreshMembers(teamId);
            this.teamContext.refreshActiveTeam();
            this.toast.info(this.i18n.t('memberRemoved'));
          }
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  async onLeaveTeam(): Promise<void> {
    const team = this.teamContext.activeTeam();
    const uid = this.currentUserId();
    if (!team || !uid) return;

    const ok = await this.confirm.confirm({
      title: this.i18n.dict().leaveTeamTitle(team.name),
      body: this.i18n.t('leaveTeamBody'),
      confirmLabel: this.i18n.t('leaveTeam'),
      danger: true,
    });
    if (!ok) return;

    this.leaving.set(true);
    this.teamsApi
      .removeMember(team.id, uid)
      .pipe(finalize(() => this.leaving.set(false)))
      .subscribe({
        next: () => {
          this.toast.info(this.i18n.t('leftTeam'));
          this.teamContext.loadMyTeams().subscribe();
          void this.router.navigate(['/dashboard']);
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  onUpdateTeam(event: Event): void {
    event.preventDefault();
    const teamId = this.teamContext.activeTeamId();
    const name = this.editName.trim();
    if (!teamId || !name) return;

    this.savingTeam.set(true);
    this.teamsApi
      .update(teamId, { name, description: this.editDescription })
      .pipe(finalize(() => this.savingTeam.set(false)))
      .subscribe({
        next: (updated) => {
          this.teamContext.setActiveTeam(updated);
          this.teamContext.loadMyTeams().subscribe();
          this.toast.info(this.i18n.t('teamUpdated'));
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  async onDeleteTeam(): Promise<void> {
    const team = this.teamContext.activeTeam();
    if (!team) return;

    const ok = await this.confirm.confirm({
      title: this.i18n.dict().deleteTeamTitle(team.name),
      body: this.i18n.t('deleteTeamBody'),
      confirmLabel: this.i18n.t('deleteTeam'),
      danger: true,
    });
    if (!ok) return;

    this.deletingTeam.set(true);
    this.teamsApi
      .delete(team.id)
      .pipe(finalize(() => this.deletingTeam.set(false)))
      .subscribe({
        next: () => {
          this.toast.info(this.i18n.t('teamDeleted'));
          this.teamContext.loadMyTeams().subscribe();
          void this.router.navigate(['/dashboard']);
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }
}
