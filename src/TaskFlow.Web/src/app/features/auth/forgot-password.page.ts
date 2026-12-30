import { ChangeDetectionStrategy, Component, OnDestroy, inject, signal } from '@angular/core';
import { FormField, email, form, required, submit } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { LucideCheckCircle2, LucideCircleX } from '@lucide/angular';
import { finalize } from 'rxjs';
import { AuthApi } from '../../core/api/auth.api';
import { ApiError } from '../../core/http/api-error';
import { TranslationService } from '../../core/i18n/translation.service';
import { StaggerDirective } from '../../shared/motion/stagger.directive';
import { AppButton } from '../../shared/ui/button';
import { AppPrefs } from '../../shared/ui/prefs';
import { AuthBrandPanel } from './components/auth-brand-panel';

interface ForgotModel {
  email: string;
}

@Component({
  selector: 'app-forgot-password-page',
  imports: [
    AuthBrandPanel,
    AppPrefs,
    AppButton,
    FormField,
    RouterLink,
    StaggerDirective,
    LucideCheckCircle2,
    LucideCircleX,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="min-h-screen grid lg:grid-cols-2">
      <app-auth-brand-panel />

      <div class="relative grid place-items-center p-8 pt-20">
        <div class="absolute top-4 end-4">
          <app-prefs />
        </div>

        <div class="w-full max-w-sm" appStagger>
          @if (sent()) {
            <div class="bg-panel border border-line rounded-2xl p-6 text-center space-y-4">
              <div class="mx-auto size-12 rounded-full bg-flow-soft text-flow grid place-items-center">
                <svg lucideCheckCircle2 class="size-6" [strokeWidth]="1.8" aria-hidden="true"></svg>
              </div>
              <h1 class="display text-2xl font-extrabold" tabindex="-1">
                {{ i18n.t('resetLinkSentTitle') }}
              </h1>
              <p class="text-slate text-[14px] leading-relaxed">
                {{ i18n.t('resetLinkSentBody') }}
              </p>
              <div class="pt-2">
                <a routerLink="/login" class="text-flow font-bold text-[14px] hover:underline">
                  {{ i18n.t('backToLogin') }}
                </a>
              </div>
            </div>
          } @else {
            <form novalidate (submit)="onSubmit($event)">
              <h1 class="display text-3xl font-extrabold" tabindex="-1">
                {{ i18n.t('forgotPasswordTitle') }}
              </h1>
              <p class="text-slate mt-1.5 text-[14px]">{{ i18n.t('forgotPasswordSub') }}</p>

              @if (formError(); as err) {
                <div
                  role="alert"
                  class="mt-6 flex gap-2.5 items-start rounded-xl bg-heat-soft text-heat px-3.5 py-3 text-[14px] font-bold"
                >
                  <svg lucideCircleX class="size-5 shrink-0 mt-0.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                  <span>{{ err }}</span>
                </div>
              }

              <div class="mt-7">
                <label class="block font-bold text-[14px] mb-1.5" for="forgot-email">
                  {{ i18n.t('email') }}
                </label>
                <input
                  id="forgot-email"
                  type="email"
                  dir="ltr"
                  autocomplete="email"
                  class="tf-transition h-10 px-3 rounded-[var(--radius-control)] bg-panel border border-line text-[14px] w-full text-start hover:border-slate/50"
                  [class.border-heat]="forgotForm.email().touched() && forgotForm.email().invalid()"
                  [attr.aria-invalid]="forgotForm.email().touched() && forgotForm.email().invalid()"
                  [formField]="forgotForm.email"
                />
                @if (forgotForm.email().touched() && forgotForm.email().invalid()) {
                  <p class="text-heat text-[13px] mt-1.5">
                    {{ forgotForm.email().errors()[0]?.message || i18n.t('emailInvalid') }}
                  </p>
                }
              </div>

              <div class="mt-7">
                <app-button
                  type="submit"
                  [fullWidth]="true"
                  [busy]="submitting()"
                  [disabled]="cooldown() > 0"
                >
                  {{ i18n.t('sendResetLink') }}
                </app-button>
              </div>

              <p class="text-center text-slate mt-6 text-[14px]">
                <a routerLink="/login" class="text-flow font-bold hover:underline">
                  {{ i18n.t('backToLogin') }}
                </a>
              </p>
            </form>
          }
        </div>
      </div>
    </div>
  `,
})
export class ForgotPasswordPage implements OnDestroy {
  protected readonly i18n = inject(TranslationService);
  private readonly authApi = inject(AuthApi);

  protected readonly model = signal<ForgotModel>({ email: '' });
  protected readonly forgotForm = form(this.model, (p) => {
    required(p.email, { message: () => this.i18n.t('fieldRequired') });
    email(p.email, { message: () => this.i18n.t('emailInvalid') });
  });

  protected readonly submitting = signal(false);
  protected readonly sent = signal(false);
  protected readonly cooldown = signal(0);
  protected readonly rawError = signal<string | null>(null);

  private cooldownTimer: ReturnType<typeof setInterval> | null = null;

  protected formError(): string | null {
    const cd = this.cooldown();
    if (cd > 0) return this.i18n.dict().tooManyAttempts(cd);
    return this.rawError();
  }

  ngOnDestroy(): void {
    this.clearCooldown();
  }

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.submitting() || this.cooldown() > 0) return;

    await submit(this.forgotForm, async () => {
      this.submitting.set(true);
      this.rawError.set(null);

      this.authApi
        .forgotPassword(this.model().email.trim())
        .pipe(finalize(() => this.submitting.set(false)))
        .subscribe({
          next: () => {
            this.sent.set(true);
          },
          error: (err: unknown) => {
            if (err instanceof ApiError && err.status === 429) {
              this.startCooldown(err.retryAfterSeconds ?? 60);
            } else {
              this.rawError.set(
                err instanceof ApiError && err.detail ? err.detail : this.i18n.t('genericError'),
              );
            }
          },
        });
    });
  }

  private startCooldown(seconds: number): void {
    this.clearCooldown();
    this.cooldown.set(Math.max(1, seconds));
    this.cooldownTimer = setInterval(() => {
      const next = this.cooldown() - 1;
      if (next <= 0) {
        this.clearCooldown();
        this.cooldown.set(0);
      } else {
        this.cooldown.set(next);
      }
    }, 1000);
  }

  private clearCooldown(): void {
    if (this.cooldownTimer) {
      clearInterval(this.cooldownTimer);
      this.cooldownTimer = null;
    }
  }
}
