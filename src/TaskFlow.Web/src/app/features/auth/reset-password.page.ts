import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormField, form, minLength, required, submit, validate } from '@angular/forms/signals';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { LucideCircleX, LucideEye, LucideEyeOff } from '@lucide/angular';
import { finalize } from 'rxjs';
import { AuthApi } from '../../core/api/auth.api';
import { LIMITS } from '../../core/api/limits';
import { AuthStore } from '../../core/auth/auth.store';
import { ApiError } from '../../core/http/api-error';
import { TranslationService } from '../../core/i18n/translation.service';
import { StaggerDirective } from '../../shared/motion/stagger.directive';
import { AppButton } from '../../shared/ui/button';
import { AppPrefs } from '../../shared/ui/prefs';
import { AuthBrandPanel } from './components/auth-brand-panel';

interface ResetModel {
  newPassword: string;
  confirmPassword: string;
}

@Component({
  selector: 'app-reset-password-page',
  imports: [
    AuthBrandPanel,
    AppPrefs,
    AppButton,
    FormField,
    RouterLink,
    StaggerDirective,
    LucideCircleX,
    LucideEye,
    LucideEyeOff,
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
          @if (!token) {
            <div class="bg-panel border border-line rounded-2xl p-6 text-center space-y-4">
              <div class="mx-auto size-12 rounded-full bg-heat-soft text-heat grid place-items-center">
                <svg lucideCircleX class="size-6" [strokeWidth]="1.8" aria-hidden="true"></svg>
              </div>
              <h1 class="display text-2xl font-extrabold" tabindex="-1">
                {{ i18n.t('invalidResetLinkTitle') }}
              </h1>
              <p class="text-slate text-[14px] leading-relaxed">
                {{ i18n.t('invalidResetLinkBody') }}
              </p>
              <div class="pt-2">
                <a routerLink="/forgot-password" class="text-flow font-bold text-[14px] hover:underline">
                  {{ i18n.t('requestNewResetLink') }}
                </a>
              </div>
            </div>
          } @else {
            <form novalidate (submit)="onSubmit($event)">
              <h1 class="display text-3xl font-extrabold" tabindex="-1">
                {{ i18n.t('resetPasswordTitle') }}
              </h1>
              <p class="text-slate mt-1.5 text-[14px]">{{ i18n.t('resetPasswordSub') }}</p>

              @if (formError(); as err) {
                <div
                  role="alert"
                  class="mt-6 flex flex-col gap-2 rounded-xl bg-heat-soft text-heat px-3.5 py-3 text-[14px]"
                >
                  <div class="flex gap-2.5 items-start font-bold">
                    <svg lucideCircleX class="size-5 shrink-0 mt-0.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                    <span>{{ err }}</span>
                  </div>
                  @if (invalidToken()) {
                    <a routerLink="/forgot-password" class="text-[13px] font-bold underline ms-7">
                      {{ i18n.t('requestNewResetLink') }}
                    </a>
                  }
                </div>
              }

              <div class="mt-7">
                <label class="block font-bold text-[14px] mb-1.5" for="reset-new-pw">
                  {{ i18n.t('newPassword') }}
                </label>
                <div class="relative">
                  <input
                    id="reset-new-pw"
                    [type]="showPassword() ? 'text' : 'password'"
                    autocomplete="new-password"
                    class="tf-transition h-10 ps-3 pe-11 rounded-[var(--radius-control)] bg-panel border border-line text-[14px] w-full hover:border-slate/50"
                    [class.border-heat]="resetForm.newPassword().touched() && resetForm.newPassword().invalid()"
                    [formField]="resetForm.newPassword"
                  />
                  <button
                    type="button"
                    class="tf-transition absolute end-1 top-1 size-8 grid place-items-center rounded-lg text-slate hover:text-ink hover:bg-ink/5 cursor-pointer"
                    [attr.aria-label]="showPassword() ? i18n.t('hidePassword') : i18n.t('showPassword')"
                    (click)="showPassword.set(!showPassword())"
                  >
                    @if (showPassword()) {
                      <svg lucideEyeOff class="size-4.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                    } @else {
                      <svg lucideEye class="size-4.5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                    }
                  </button>
                </div>
                <p class="text-slate text-[13px] mt-1.5">{{ i18n.t('passwordHint') }}</p>
                @if (resetForm.newPassword().touched() && resetForm.newPassword().invalid()) {
                  <p class="text-heat text-[13px] mt-1">
                    {{ resetForm.newPassword().errors()[0]?.message }}
                  </p>
                }
              </div>

              <div class="mt-5">
                <label class="block font-bold text-[14px] mb-1.5" for="reset-cfm-pw">
                  {{ i18n.t('confirmPassword') }}
                </label>
                <input
                  id="reset-cfm-pw"
                  [type]="showPassword() ? 'text' : 'password'"
                  autocomplete="new-password"
                  class="tf-transition h-10 px-3 rounded-[var(--radius-control)] bg-panel border border-line text-[14px] w-full hover:border-slate/50"
                  [class.border-heat]="resetForm.confirmPassword().touched() && resetForm.confirmPassword().invalid()"
                  [formField]="resetForm.confirmPassword"
                />
                @if (resetForm.confirmPassword().touched() && resetForm.confirmPassword().invalid()) {
                  <p class="text-heat text-[13px] mt-1.5">
                    {{ resetForm.confirmPassword().errors()[0]?.message }}
                  </p>
                }
              </div>

              <div class="mt-7">
                <app-button type="submit" [fullWidth]="true" [busy]="submitting()">
                  {{ i18n.t('resetPasswordBtn') }}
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
export class ResetPasswordPage {
  protected readonly i18n = inject(TranslationService);
  private readonly authApi = inject(AuthApi);
  private readonly auth = inject(AuthStore);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly token = (this.route.snapshot.queryParamMap.get('token') ?? '').trim();

  protected readonly model = signal<ResetModel>({ newPassword: '', confirmPassword: '' });
  protected readonly resetForm = form(this.model, (p) => {
    required(p.newPassword, { message: () => this.i18n.t('fieldRequired') });
    minLength(p.newPassword, LIMITS.PASSWORD_MIN, {
      message: () => this.i18n.t('passwordShort'),
    });
    required(p.confirmPassword, { message: () => this.i18n.t('fieldRequired') });
    validate(p.confirmPassword, ({ value }) => {
      if (value() !== this.model().newPassword) {
        return { kind: 'mismatch', message: this.i18n.t('passwordMismatch') };
      }
      return null;
    });
  });

  protected readonly showPassword = signal(false);
  protected readonly submitting = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly invalidToken = signal(false);

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    if (!this.token || this.submitting()) return;

    await submit(this.resetForm, async () => {
      this.submitting.set(true);
      this.formError.set(null);
      this.invalidToken.set(false);

      this.authApi
        .resetPassword(this.token, this.model().newPassword)
        .pipe(finalize(() => this.submitting.set(false)))
        .subscribe({
          next: () => {
            void this.auth.clearSessionSilent().then(() => {
              void this.router.navigate(['/login'], { queryParams: { reason: 'reset' } });
            });
          },
          error: (err: unknown) => {
            if (err instanceof ApiError && err.status === 400) {
              this.invalidToken.set(true);
              this.formError.set(err.detail || this.i18n.t('invalidResetLinkBody'));
            } else {
              this.formError.set(
                err instanceof ApiError && err.detail ? err.detail : this.i18n.t('genericError'),
              );
            }
          },
        });
    });
  }
}
