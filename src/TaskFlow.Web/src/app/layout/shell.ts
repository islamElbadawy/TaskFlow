import { A11yModule } from '@angular/cdk/a11y';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterRenderEffect,
  computed,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import {
  LucideActivity,
  LucideBell,
  LucideChevronDown,
  LucideCompass,
  LucideLogOut,
  LucideShieldCheck,
  LucideUser,
} from '@lucide/angular';
import { filter } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Notification, TeamRole } from '../core/api/models';
import { AuthStore } from '../core/auth/auth.store';
import { formatNotificationMessage } from '../core/i18n/notification-text';
import { RelTimePipe } from '../core/i18n/rel-time.pipe';
import { TranslationService } from '../core/i18n/translation.service';
import { NotificationsStore } from '../core/realtime/notifications.store';
import { TeamContextStore } from '../core/teams/team-context.store';
import { ToastService } from '../core/toast/toast.service';
import { WelcomeTourComponent } from '../shared/tour/welcome-tour.component';
import { WelcomeTourService } from '../shared/tour/welcome-tour.service';
import { AppAvatar } from '../shared/ui/avatar';
import { BrandMark } from '../shared/ui/brand-mark';
import { AppPrefs } from '../shared/ui/prefs';

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    A11yModule,
    BrandMark,
    AppPrefs,
    AppAvatar,
    WelcomeTourComponent,
    RelTimePipe,
    LucideActivity,
    LucideChevronDown,
    LucideCompass,
    LucideBell,
    LucideShieldCheck,
    LucideUser,
    LucideLogOut,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(document:click)': 'onDocumentClick($event)',
    '(document:keydown.escape)': 'closePopovers()',
    '(window:resize)': 'positionIndicator()',
    '(window:offline)': 'onOffline()',
  },
  template: `
    <a
      href="#main-content"
      class="sr-only focus:not-sr-only focus:fixed focus:top-2 focus:start-2 z-50 inline-flex items-center h-10 px-4 rounded-[var(--radius-control)] bg-flow text-on-flow font-bold text-[14px]"
    >
      {{ i18n.t('skipToContent') }}
    </a>

    <div class="min-h-screen">
      <header class="tf-topbar sticky top-0 z-30 bg-paper/85 backdrop-blur-md border-b border-line">
        <div class="max-w-6xl mx-auto px-4 md:px-8 h-16 flex items-center gap-4 sm:gap-6">
          <a routerLink="/dashboard" class="flex items-center gap-2.5 shrink-0">
            <app-brand-mark sizeClass="size-8" />
            <span class="display text-xl font-extrabold">Taskaty</span>
          </a>

          <nav
            #navRef
            class="hidden md:flex relative items-center gap-1 h-full"
            [attr.aria-label]="i18n.t('mainNav')"
          >
            <span
              #indicatorRef
              class="absolute bottom-0 start-0 h-[3px] w-[1px] rounded-t-[3px] bg-flow pointer-events-none"
              style="transform-origin: 0 0; opacity: 0; transition: transform 420ms var(--ease-spring), opacity 200ms"
              aria-hidden="true"
            ></span>

            <a
              routerLink="/dashboard"
              [class.text-ink]="isDashboardActive()"
              [class.font-bold]="isDashboardActive()"
              [class.text-slate]="!isDashboardActive()"
              [attr.aria-current]="isDashboardActive() ? 'page' : null"
              class="tf-transition relative z-[1] flex items-center gap-2 h-10 px-3 rounded-[var(--radius-control)] hover:text-ink hover:bg-ink/5 whitespace-nowrap"
            >
              <svg lucideActivity class="size-[18px]" [strokeWidth]="1.8" aria-hidden="true"></svg>
              <span>{{ i18n.t('today') }}</span>
            </a>

            @if (isSuperAdmin()) {
              <a
                routerLink="/admin"
                [class.text-ink]="isAdminActive()"
                [class.font-bold]="isAdminActive()"
                [class.text-slate]="!isAdminActive()"
                [attr.aria-current]="isAdminActive() ? 'page' : null"
                class="tf-transition relative z-[1] flex items-center gap-2 h-10 px-3 rounded-[var(--radius-control)] hover:text-ink hover:bg-ink/5 whitespace-nowrap"
              >
                <svg lucideShieldCheck class="size-[18px]" [strokeWidth]="1.8" aria-hidden="true"></svg>
                <span>{{ i18n.t('superAdminNav') }}</span>
              </a>
            }
          </nav>

          <!-- Team Switcher -->
          <div class="relative" #teamWrap>
            <button
              type="button"
              data-tour="team-switcher"
              class="tf-transition flex items-center gap-2 h-9 px-3 rounded-[var(--radius-control)] bg-sunk border border-line hover:border-slate/40 text-sm cursor-pointer max-w-[200px] sm:max-w-[260px]"
              [attr.aria-expanded]="teamMenuOpen()"
              aria-haspopup="menu"
              (click)="toggleTeamMenu($event)"
            >
              <span class="truncate font-bold">
                <bdi>{{ teamContext.activeTeam()?.name ?? i18n.t('switchTeam') }}</bdi>
              </span>
              <svg lucideChevronDown class="size-4 text-slate shrink-0" [strokeWidth]="2" aria-hidden="true"></svg>
            </button>

            @if (teamMenuOpen()) {
              <div
                cdkTrapFocus
                role="menu"
                class="tf-menu-in absolute top-11 start-0 w-72 bg-panel border border-line rounded-2xl p-2 shadow-xl z-40"
              >
                <div class="px-3 py-1.5 text-xs font-bold text-slate">{{ i18n.t('myTeams') }}</div>
                @if (teamContext.myTeams().length === 0) {
                  <p class="px-3 py-3 text-xs text-slate">{{ i18n.t('noTeamsMatchFilter') }}</p>
                } @else {
                  <ul class="max-h-72 overflow-y-auto">
                    @for (t of teamContext.myTeams(); track t.id) {
                      <li>
                        <a
                          [routerLink]="['/teams', t.id, 'board']"
                          role="menuitem"
                          class="tf-transition flex items-center justify-between gap-2 px-3 py-2 rounded-lg text-sm hover:bg-ink/5"
                          [class.bg-flow/10]="teamContext.activeTeamId() === t.id"
                          [class.font-bold]="teamContext.activeTeamId() === t.id"
                          (click)="closePopovers()"
                        >
                          <span class="truncate"><bdi>{{ t.name }}</bdi></span>
                          <span class="text-[11px] font-bold text-slate shrink-0">
                            {{ roleLabel(t.myRole) }}
                          </span>
                        </a>
                      </li>
                    }
                  </ul>
                }
                <div class="border-t border-line mt-1 pt-1">
                  <a
                    routerLink="/dashboard"
                    role="menuitem"
                    class="tf-transition flex items-center h-9 px-3 rounded-lg text-sm font-bold text-flow hover:bg-ink/5"
                    (click)="closePopovers()"
                  >
                    + {{ i18n.t('createTeam') }}
                  </a>
                </div>
              </div>
            }
          </div>

          <div class="ms-auto flex items-center gap-2">
            <div class="hidden lg:block">
              <app-prefs />
            </div>

            <!-- Notifications bell -->
            <div class="relative" #bellWrap>
              <button
                type="button"
                data-tour="notifications-bell"
                class="tf-transition tf-press relative size-10 grid place-items-center rounded-[var(--radius-control)] text-slate hover:text-ink hover:bg-ink/5 cursor-pointer"
                [attr.aria-expanded]="bellOpen()"
                aria-haspopup="true"
                [attr.aria-label]="i18n.dict().unreadBadge(notifications.unreadCount())"
                (click)="toggleBell($event)"
              >
                <svg
                  lucideBell
                  class="size-5"
                  [class.tf-ring]="ringing()"
                  [strokeWidth]="1.8"
                  aria-hidden="true"
                ></svg>
                @if (notifications.unreadCount() > 0) {
                  <span
                    class="num absolute -top-0.5 -end-0.5 min-w-5 h-5 px-1 rounded-full bg-heat text-on-heat text-[11px] leading-5 text-center ring-2 ring-paper"
                    [class.tf-bump]="bumping()"
                  >
                    {{ i18n.formatNumber(notifications.unreadCount()) }}
                  </span>
                }
              </button>

              @if (bellOpen()) {
                <div
                  cdkTrapFocus
                  class="tf-menu-in absolute top-12 -end-12 sm:end-0 w-[min(22rem,calc(100vw-2rem))] bg-panel border border-line rounded-2xl p-2 shadow-xl z-40"
                >
                  <div class="flex justify-between items-center px-3 py-2">
                    <span class="display font-bold">{{ i18n.t('notifications') }}</span>
                    @if (notifications.unreadCount() > 0) {
                      <button
                        type="button"
                        class="text-flow text-sm font-bold hover:underline cursor-pointer"
                        (click)="onMarkAllRead()"
                      >
                        {{ i18n.t('markAllRead') }}
                      </button>
                    }
                  </div>

                  @if (notifications.recent().length === 0) {
                    <p class="px-3 py-6 text-center text-slate text-[14px]">
                      {{ i18n.t('caughtUp') }}
                    </p>
                  } @else {
                    <ul class="text-[14px] max-h-80 overflow-y-auto">
                      @for (item of notifications.recent(); track item.id) {
                        <li>
                          <button
                            type="button"
                            class="tf-transition w-full text-start flex gap-3 px-3 py-2.5 rounded-lg hover:bg-ink/5 cursor-pointer"
                            (click)="onOpenNotification(item)"
                          >
                            <span
                              class="mt-2 size-2 rounded-full shrink-0"
                              [class.bg-flow]="!item.isRead"
                              [class.bg-transparent]="item.isRead"
                              aria-hidden="true"
                            ></span>
                            <span class="flex-1 min-w-0">
                              <span class="block" [class.font-bold]="!item.isRead">
                                {{ notificationText(item) }}
                              </span>
                              <span class="block text-xs text-slate mt-0.5">
                                {{ item.createdAt | relTime }}
                              </span>
                            </span>
                          </button>
                        </li>
                      }
                    </ul>
                  }

                  <div class="border-t border-line mt-1 pt-1">
                    <a
                      routerLink="/notifications"
                      class="tf-transition w-full flex items-center justify-center h-9 px-3 rounded-lg hover:bg-ink/5 text-[14px] text-flow font-bold"
                      (click)="closePopovers()"
                    >
                      {{ i18n.t('seeAllNotifications') }}
                    </a>
                  </div>
                </div>
              }
            </div>

            <!-- Account menu -->
            <div class="relative sm:border-s border-line sm:ps-2 ms-1" #acctWrap>
              <button
                type="button"
                data-tour="account-menu"
                class="tf-transition flex items-center gap-2.5 px-2 rounded-[var(--radius-control)] h-10 hover:bg-ink/5 cursor-pointer"
                aria-haspopup="menu"
                [attr.aria-expanded]="accountOpen()"
                [attr.aria-label]="userName()"
                (click)="toggleAccount($event)"
              >
                <app-avatar [name]="userName()" [avatarUrl]="auth.user()?.avatarUrl" size="lg" [solid]="true" />
                <span class="leading-tight hidden xl:block text-start">
                  <span class="block font-bold text-sm"><bdi>{{ userName() }}</bdi></span>
                </span>
              </button>

              @if (accountOpen()) {
                <div
                  cdkTrapFocus
                  role="menu"
                  class="tf-menu-in absolute top-12 end-0 w-72 bg-panel border border-line rounded-2xl p-2 shadow-xl z-40"
                >
                  <div class="px-3 py-2">
                    <p class="font-bold"><bdi>{{ userName() }}</bdi></p>
                    <p class="text-[13px] text-slate truncate text-start" dir="ltr">
                      {{ auth.user()?.email }}
                    </p>
                  </div>

                  <div class="lg:hidden px-3 py-2 border-t border-line">
                    <app-prefs />
                  </div>

                  <div class="border-t border-line mt-1 pt-1">
                    <button
                      type="button"
                      role="menuitem"
                      class="tf-transition w-full text-start flex items-center gap-2.5 h-9 px-3 rounded-lg hover:bg-ink/5 text-[14px] cursor-pointer"
                      (click)="onStartTour()"
                    >
                      <svg
                        lucideCompass
                        class="size-[18px] text-slate"
                        [strokeWidth]="1.8"
                        aria-hidden="true"
                      ></svg>
                      <span>{{ i18n.t('quickTour') }}</span>
                    </button>
                    <a
                      routerLink="/profile"
                      role="menuitem"
                      class="tf-transition w-full text-start flex items-center gap-2.5 h-9 px-3 rounded-lg hover:bg-ink/5 text-[14px]"
                      (click)="closePopovers()"
                    >
                      <svg
                        lucideUser
                        class="size-[18px] text-slate"
                        [strokeWidth]="1.8"
                        aria-hidden="true"
                      ></svg>
                      <span>{{ i18n.t('profile') }}</span>
                    </a>
                    <button
                      type="button"
                      role="menuitem"
                      class="tf-transition w-full text-start flex items-center gap-2.5 h-9 px-3 rounded-lg hover:bg-ink/5 text-[14px] cursor-pointer"
                      (click)="onLogOut()"
                    >
                      <svg
                        lucideLogOut
                        class="size-[18px] text-slate rtl:-scale-x-100"
                        [strokeWidth]="1.8"
                        aria-hidden="true"
                      ></svg>
                      <span>{{ i18n.t('logOut') }}</span>
                    </button>
                  </div>
                </div>
              }
            </div>
          </div>
        </div>
      </header>

      <main id="main-content" class="max-w-6xl mx-auto px-4 md:px-8 py-8">
        <router-outlet />
      </main>
    </div>

    <app-welcome-tour />
  `,
})
export class AppShell {
  protected readonly auth = inject(AuthStore);
  protected readonly i18n = inject(TranslationService);
  protected readonly notifications = inject(NotificationsStore);
  protected readonly teamContext = inject(TeamContextStore);
  private readonly welcomeTour = inject(WelcomeTourService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  private readonly navRef = viewChild<ElementRef<HTMLElement>>('navRef');
  private readonly indicatorRef = viewChild<ElementRef<HTMLElement>>('indicatorRef');
  private readonly teamWrap = viewChild<ElementRef<HTMLElement>>('teamWrap');
  private readonly bellWrap = viewChild<ElementRef<HTMLElement>>('bellWrap');
  private readonly acctWrap = viewChild<ElementRef<HTMLElement>>('acctWrap');

  protected readonly teamMenuOpen = signal(false);
  protected readonly bellOpen = signal(false);
  protected readonly accountOpen = signal(false);
  protected readonly ringing = signal(false);
  protected readonly bumping = signal(false);
  private readonly currentUrl = signal(this.router.url);

  protected readonly userName = computed(() => this.auth.user()?.fullName ?? '');
  protected readonly isSuperAdmin = computed(() => this.auth.user()?.isSuperAdmin === true);
  protected readonly isDashboardActive = computed(() =>
    /^\/dashboard(?:$|[/?#/])/.test(this.currentUrl()),
  );
  protected readonly isAdminActive = computed(() =>
    /^\/admin(?:$|[/?#/])/.test(this.currentUrl()),
  );

  constructor() {
    this.teamContext.loadMyTeams().subscribe();

    this.router.events
      .pipe(
        filter((e): e is NavigationEnd => e instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe((e) => {
        this.closePopovers();
        this.currentUrl.set(e.urlAfterRedirects);
      });

    afterRenderEffect(() => {
      this.currentUrl();
      this.i18n.lang();
      this.isSuperAdmin();
      this.isDashboardActive();
      this.isAdminActive();
      this.positionIndicator();
      requestAnimationFrame(() => this.positionIndicator());
    });

    if (typeof document !== 'undefined' && document.fonts?.ready) {
      void document.fonts.ready.then(() => this.positionIndicator());
    }

    effect(() => {
      const tick = this.notifications.ringTick();
      if (tick > 0) {
        this.ringing.set(false);
        requestAnimationFrame(() => this.ringing.set(true));
        setTimeout(() => this.ringing.set(false), 750);
      }
    });

    effect(() => {
      const tick = this.notifications.badgeTick();
      if (tick > 0) {
        this.bumping.set(false);
        requestAnimationFrame(() => this.bumping.set(true));
        setTimeout(() => this.bumping.set(false), 400);
      }
    });
  }

  protected roleLabel(role: TeamRole): string {
    if (role === 'Admin') return this.i18n.t('roleAdmin');
    if (role === 'Manager') return this.i18n.t('roleManager');
    return this.i18n.t('roleMember');
  }

  protected toggleTeamMenu(event: Event): void {
    event.stopPropagation();
    const next = !this.teamMenuOpen();
    this.bellOpen.set(false);
    this.accountOpen.set(false);
    this.teamMenuOpen.set(next);
    if (next) {
      this.teamContext.loadMyTeams(false).subscribe();
    }
  }

  protected toggleBell(event: Event): void {
    event.stopPropagation();
    const next = !this.bellOpen();
    this.teamMenuOpen.set(false);
    this.accountOpen.set(false);
    this.bellOpen.set(next);
  }

  protected toggleAccount(event: Event): void {
    event.stopPropagation();
    const next = !this.accountOpen();
    this.teamMenuOpen.set(false);
    this.bellOpen.set(false);
    this.accountOpen.set(next);
  }

  protected closePopovers(): void {
    this.teamMenuOpen.set(false);
    this.bellOpen.set(false);
    this.accountOpen.set(false);
  }

  protected onDocumentClick(event: Event): void {
    const target = event.target as Node | null;
    if (!target) return;
    if (this.teamMenuOpen() && !this.teamWrap()?.nativeElement.contains(target)) {
      this.teamMenuOpen.set(false);
    }
    if (this.bellOpen() && !this.bellWrap()?.nativeElement.contains(target)) {
      this.bellOpen.set(false);
    }
    if (this.accountOpen() && !this.acctWrap()?.nativeElement.contains(target)) {
      this.accountOpen.set(false);
    }
  }

  protected onOffline(): void {
    this.toast.error(this.i18n.t('offlineToast'));
  }

  protected notificationText(item: Notification): string {
    return formatNotificationMessage(item, this.i18n.lang(), this.i18n.dict());
  }

  protected onOpenNotification(item: Notification): void {
    this.closePopovers();
    this.notifications.markRead(item).subscribe();
    if (item.type === 'Welcome') {
      this.welcomeTour.start();
    } else if (item.relatedTeamId && item.relatedTaskId) {
      void this.router.navigate(['/teams', item.relatedTeamId, 'tasks', item.relatedTaskId]);
    } else if (item.relatedTeamId) {
      void this.router.navigate(['/teams', item.relatedTeamId]);
    } else if (item.relatedTaskId) {
      void this.router.navigate(['/tasks', item.relatedTaskId]);
    }
  }

  protected onStartTour(): void {
    this.closePopovers();
    this.welcomeTour.start();
  }

  protected onMarkAllRead(): void {
    this.notifications.markAllRead().subscribe((count) => {
      this.toast.info(this.i18n.dict().markedReadCount(count));
    });
  }

  protected async onLogOut(): Promise<void> {
    this.closePopovers();
    await this.auth.signOut('manual');
  }

  protected positionIndicator(): void {
    const nav = this.navRef()?.nativeElement;
    const ind = this.indicatorRef()?.nativeElement;
    if (!nav || !ind) return;

    const active = nav.querySelector<HTMLElement>('[aria-current="page"]');
    if (!active) {
      ind.style.opacity = '0';
      ind.style.transform = 'translateX(0px) scaleX(0)';
      return;
    }

    const navRect = nav.getBoundingClientRect();
    const activeRect = active.getBoundingClientRect();
    const offsetX = activeRect.left - navRect.left + 10;
    const width = Math.max(0, activeRect.width - 20);
    ind.style.opacity = '1';
    ind.style.insetInlineStart = 'auto';
    ind.style.left = '0px';
    ind.style.right = 'auto';
    ind.style.transform = `translateX(${offsetX}px) scaleX(${width})`;
  }
}
