import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';
import { User } from '../../core/api/models';
import { AuthStore } from '../../core/auth/auth.store';
import { AppStorage } from '../../core/storage/storage';
import { WelcomeTourService } from './welcome-tour.service';

class MemoryStorage {
  private readonly map = new Map<string, string>();
  get(key: string): string | null {
    return this.map.get(key) ?? null;
  }
  set(key: string, value: string): void {
    this.map.set(key, value);
  }
  remove(key: string): void {
    this.map.delete(key);
  }
}

function makeUser(overrides: Partial<User> = {}): User {
  return {
    id: 'user-1',
    firstName: 'Test',
    lastName: 'User',
    fullName: 'Test User',
    email: 'test@taskflow.dev',
    isActive: true,
    createdAt: new Date().toISOString(),
    hasPassword: true,
    isSuperAdmin: false,
    ...overrides,
  };
}

describe('WelcomeTourService', () => {
  function setup(user: User | null = makeUser()) {
    const storage = new MemoryStorage();
    const authMock = {
      user: () => user,
    };

    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'dashboard', children: [] }]),
        WelcomeTourService,
        { provide: AppStorage, useValue: storage },
        { provide: AuthStore, useValue: authMock },
      ],
    });

    return {
      service: TestBed.inject(WelcomeTourService),
      router: TestBed.inject(Router),
      storage,
    };
  }

  it('auto-starts once for a brand-new user and persists seen state on complete', () => {
    const user = makeUser({ createdAt: new Date().toISOString() });
    const { service } = setup(user);

    service.maybeAutoStart(user, 1);
    expect(service.active()).toBe(true);
    expect(service.stepIndex()).toBe(0);

    service.complete();
    expect(service.active()).toBe(false);
    expect(service.hasSeen(user.id)).toBe(true);

    service.maybeAutoStart(user, 0);
    expect(service.active()).toBe(false);
  });

  it('does not auto-start for an existing user who already has teams', () => {
    const oldDate = new Date(Date.now() - 48 * 60 * 60 * 1000).toISOString();
    const user = makeUser({ id: 'old-user', createdAt: oldDate });
    const { service } = setup(user);

    service.maybeAutoStart(user, 2);
    expect(service.active()).toBe(false);
  });

  it('supports next, prev, goTo, and replay via start()', async () => {
    const user = makeUser({ id: 'replay-user' });
    const { service, router } = setup(user);
    vi.spyOn(router, 'navigate').mockResolvedValue(true);

    service.start();
    await Promise.resolve();
    expect(service.active()).toBe(true);
    expect(service.isFirst()).toBe(true);

    service.next();
    expect(service.stepIndex()).toBe(1);

    service.prev();
    expect(service.stepIndex()).toBe(0);

    service.goTo(service.totalSteps - 1);
    expect(service.isLast()).toBe(true);

    // Clicking next on the last step completes the tour
    service.next();
    expect(service.active()).toBe(false);
    expect(service.hasSeen(user.id)).toBe(true);

    // Replay still works after completion
    service.start();
    await Promise.resolve();
    expect(service.active()).toBe(true);
    expect(service.stepIndex()).toBe(0);
  });
});
