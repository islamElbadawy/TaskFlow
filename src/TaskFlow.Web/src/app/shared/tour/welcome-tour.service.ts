import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Dictionary } from '../../../i18n/en';
import { User } from '../../core/api/models';
import { AuthStore } from '../../core/auth/auth.store';
import { parseUtcDate } from '../../core/domain/due-date';
import { AppStorage } from '../../core/storage/storage';

export type TourStepIcon = 'brand' | 'plus' | 'users' | 'kanban' | 'bell' | 'user';
type TourTextKey = { [K in keyof Dictionary]: Dictionary[K] extends string ? K : never }[keyof Dictionary];

export interface TourStep {
  readonly id: string;
  readonly target: string | null;
  readonly titleKey: TourTextKey;
  readonly bodyKey: TourTextKey;
  readonly icon: TourStepIcon;
}

export const WELCOME_TOUR_STEPS: readonly TourStep[] = [
  {
    id: 'welcome',
    target: null,
    titleKey: 'tourWelcomeTitle',
    bodyKey: 'tourWelcomeBody',
    icon: 'brand',
  },
  {
    id: 'create-team',
    target: 'create-team',
    titleKey: 'tourCreateTeamTitle',
    bodyKey: 'tourCreateTeamBody',
    icon: 'plus',
  },
  {
    id: 'team-switcher',
    target: 'team-switcher',
    titleKey: 'tourTeamSwitcherTitle',
    bodyKey: 'tourTeamSwitcherBody',
    icon: 'users',
  },
  {
    id: 'your-work',
    target: 'your-work',
    titleKey: 'tourYourWorkTitle',
    bodyKey: 'tourYourWorkBody',
    icon: 'kanban',
  },
  {
    id: 'notifications',
    target: 'notifications-bell',
    titleKey: 'tourNotificationsTitle',
    bodyKey: 'tourNotificationsBody',
    icon: 'bell',
  },
  {
    id: 'account',
    target: 'account-menu',
    titleKey: 'tourAccountTitle',
    bodyKey: 'tourAccountBody',
    icon: 'user',
  },
];

const NEW_ACCOUNT_WINDOW_MS = 24 * 60 * 60 * 1000;

@Injectable({ providedIn: 'root' })
export class WelcomeTourService {
  private readonly storage = inject(AppStorage);
  private readonly auth = inject(AuthStore);
  private readonly router = inject(Router);

  readonly steps = WELCOME_TOUR_STEPS;
  readonly totalSteps = this.steps.length;

  readonly active = signal(false);
  readonly stepIndex = signal(0);

  readonly currentStep = computed<TourStep>(() => this.steps[this.stepIndex()] ?? this.steps[0]);
  readonly isFirst = computed(() => this.stepIndex() === 0);
  readonly isLast = computed(() => this.stepIndex() >= this.totalSteps - 1);

  hasSeen(userId: string): boolean {
    return this.storage.get(this.storageKey(userId)) === 'done';
  }

  maybeAutoStart(user: User, teamCount: number): void {
    if (this.active() || this.hasSeen(user.id)) return;

    const createdMs = parseUtcDate(user.createdAt).getTime();
    const isNewAccount = !Number.isNaN(createdMs) && Date.now() - createdMs < NEW_ACCOUNT_WINDOW_MS;

    if (isNewAccount || teamCount === 0) {
      this.stepIndex.set(0);
      this.active.set(true);
    }
  }

  start(): void {
    if (!this.router.url.startsWith('/dashboard')) {
      void this.router.navigate(['/dashboard']).then(() => {
        this.stepIndex.set(0);
        this.active.set(true);
      });
      return;
    }

    this.stepIndex.set(0);
    this.active.set(true);
  }

  next(): void {
    if (this.isLast()) {
      this.complete();
      return;
    }
    this.stepIndex.update((i) => Math.min(this.totalSteps - 1, i + 1));
  }

  prev(): void {
    this.stepIndex.update((i) => Math.max(0, i - 1));
  }

  goTo(index: number): void {
    const clamped = Math.max(0, Math.min(this.totalSteps - 1, index));
    this.stepIndex.set(clamped);
  }

  complete(): void {
    const userId = this.auth.user()?.id;
    if (userId) {
      this.storage.set(this.storageKey(userId), 'done');
    }
    this.active.set(false);
  }

  skip(): void {
    this.complete();
  }

  private storageKey(userId: string): string {
    return `tf-welcome-tour-v1:${userId}`;
  }
}
