import { A11yModule } from '@angular/cdk/a11y';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import {
  LucideBell,
  LucideKanban,
  LucidePlus,
  LucideUser,
  LucideUsers,
  LucideX,
} from '@lucide/angular';
import { TranslationService } from '../../core/i18n/translation.service';
import { BrandMark } from '../ui/brand-mark';
import { AppButton } from '../ui/button';
import { WelcomeTourService } from './welcome-tour.service';

interface RectBox {
  top: number;
  left: number;
  width: number;
  height: number;
}

const SPOTLIGHT_PAD = 6;
const CARD_GAP = 14;
const VIEWPORT_MARGIN = 16;

@Component({
  selector: 'app-welcome-tour',
  imports: [
    A11yModule,
    BrandMark,
    AppButton,
    LucideX,
    LucidePlus,
    LucideUsers,
    LucideKanban,
    LucideBell,
    LucideUser,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(window:resize)': 'scheduleMeasure()',
    '(window:scroll)': 'scheduleMeasure()',
    '(document:keydown)': 'onKeydown($event)',
  },
  template: `
    @if (tour.active()) {
      <!-- Clickable dismiss backdrop -->
      <button
        type="button"
        class="fixed inset-0 z-[59] border-0 p-0 cursor-default"
        [class.bg-ink/55]="!targetRect()"
        [class.backdrop-blur-[2px]]="!targetRect()"
        [class.bg-transparent]="!!targetRect()"
        [attr.aria-label]="i18n.t('close')"
        (click)="tour.skip()"
      ></button>

      <!-- Spotlight ring -->
      @if (targetRect(); as rect) {
        <div
          class="fixed z-[60] pointer-events-none rounded-xl border-2 border-flow transition-all duration-200"
          [style.top.px]="rect.top"
          [style.left.px]="rect.left"
          [style.width.px]="rect.width"
          [style.height.px]="rect.height"
          style="box-shadow: 0 0 0 9999px rgba(16, 22, 21, 0.58);"
          aria-hidden="true"
        ></div>
      }

      <!-- Tour dialog card -->
      <div
        role="dialog"
        aria-modal="true"
        cdkTrapFocus
        cdkTrapFocusAutoCapture
        class="fixed z-[61] bg-panel border border-line rounded-2xl shadow-2xl p-6 w-[min(24rem,calc(100vw-2rem))] tf-menu-in"
        [style.top]="cardPosition().top"
        [style.left]="cardPosition().left"
        [style.transform]="cardPosition().transform"
      >
        <div class="flex items-start justify-between gap-3">
          <div class="flex items-center gap-3">
            @switch (tour.currentStep().icon) {
              @case ('brand') {
                <app-brand-mark sizeClass="size-10" />
              }
              @case ('plus') {
                <span class="size-10 rounded-xl bg-flow/15 text-flow grid place-items-center shrink-0">
                  <svg lucidePlus class="size-5" [strokeWidth]="2" aria-hidden="true"></svg>
                </span>
              }
              @case ('users') {
                <span class="size-10 rounded-xl bg-flow/15 text-flow grid place-items-center shrink-0">
                  <svg lucideUsers class="size-5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                </span>
              }
              @case ('kanban') {
                <span class="size-10 rounded-xl bg-flow/15 text-flow grid place-items-center shrink-0">
                  <svg lucideKanban class="size-5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                </span>
              }
              @case ('bell') {
                <span class="size-10 rounded-xl bg-flow/15 text-flow grid place-items-center shrink-0">
                  <svg lucideBell class="size-5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                </span>
              }
              @case ('user') {
                <span class="size-10 rounded-xl bg-flow/15 text-flow grid place-items-center shrink-0">
                  <svg lucideUser class="size-5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                </span>
              }
            }
            <span class="text-xs font-bold text-slate num">
              {{ i18n.dict().tourStepOf(tour.stepIndex() + 1, tour.totalSteps) }}
            </span>
          </div>

          <button
            type="button"
            class="tf-transition size-8 -me-1 -mt-1 grid place-items-center rounded-lg text-slate hover:text-ink hover:bg-ink/5 cursor-pointer"
            [attr.aria-label]="i18n.t('close')"
            (click)="tour.skip()"
          >
            <svg lucideX class="size-4" [strokeWidth]="2" aria-hidden="true"></svg>
          </button>
        </div>

        <h2 class="display text-lg font-extrabold mt-4">
          {{ i18n.t(tour.currentStep().titleKey) }}
        </h2>
        <p class="text-slate text-sm mt-2 leading-relaxed">
          {{ i18n.t(tour.currentStep().bodyKey) }}
        </p>

        <!-- Progress dots -->
        <div class="flex items-center justify-center gap-1.5 mt-5" role="group">
          @for (step of tour.steps; track step.id; let idx = $index) {
            <button
              type="button"
              class="tf-transition h-1.5 rounded-full cursor-pointer"
              [class.w-5]="tour.stepIndex() === idx"
              [class.bg-flow]="tour.stepIndex() === idx"
              [class.w-1.5]="tour.stepIndex() !== idx"
              [class.bg-line]="tour.stepIndex() !== idx"
              [attr.aria-label]="i18n.dict().tourStepOf(idx + 1, tour.totalSteps)"
              [attr.aria-current]="tour.stepIndex() === idx ? 'step' : null"
              (click)="tour.goTo(idx)"
            ></button>
          }
        </div>

        <!-- Actions -->
        <div class="flex items-center justify-between gap-2 mt-5 pt-4 border-t border-line">
          <div class="flex items-center gap-1.5">
            @if (tour.isFirst()) {
              <app-button variant="quiet" size="sm" (click)="tour.skip()">
                {{ i18n.t('tourSkip') }}
              </app-button>
            } @else {
              <app-button variant="quiet" size="sm" (click)="tour.prev()">
                {{ i18n.t('tourBack') }}
              </app-button>
              <app-button variant="quiet" size="sm" (click)="tour.skip()">
                {{ i18n.t('tourSkip') }}
              </app-button>
            }
          </div>

          <app-button size="sm" (click)="tour.next()">
            @if (tour.isFirst()) {
              {{ i18n.t('tourStart') }}
            } @else if (tour.isLast()) {
              {{ i18n.t('tourFinish') }}
            } @else {
              {{ i18n.t('tourNext') }}
            }
          </app-button>
        </div>
      </div>
    }
  `,
})
export class WelcomeTourComponent {
  protected readonly tour = inject(WelcomeTourService);
  protected readonly i18n = inject(TranslationService);

  protected readonly targetRect = signal<RectBox | null>(null);
  private rafId: number | null = null;

  protected readonly cardPosition = computed(() => {
    const rect = this.targetRect();
    if (!rect || typeof window === 'undefined') {
      return {
        top: '50%',
        left: '50%',
        transform: 'translate(-50%, -50%)',
      };
    }

    const vw = window.innerWidth;
    const vh = window.innerHeight;
    const cardWidth = Math.min(384, vw - VIEWPORT_MARGIN * 2);
    const estimatedCardHeight = 250;

    let left = rect.left + rect.width / 2 - cardWidth / 2;
    left = Math.max(VIEWPORT_MARGIN, Math.min(left, vw - cardWidth - VIEWPORT_MARGIN));

    const spaceBelow = vh - (rect.top + rect.height);
    const top =
      spaceBelow >= estimatedCardHeight + CARD_GAP + VIEWPORT_MARGIN
        ? rect.top + rect.height + CARD_GAP
        : Math.max(VIEWPORT_MARGIN, rect.top - estimatedCardHeight - CARD_GAP);

    return {
      top: `${Math.round(top)}px`,
      left: `${Math.round(left)}px`,
      transform: 'none',
    };
  });

  constructor() {
    effect(() => {
      const isActive = this.tour.active();
      const step = this.tour.currentStep();

      untracked(() => {
        if (!isActive) {
          this.targetRect.set(null);
          return;
        }
        this.measureCurrentStep(step.target, true);
      });
    });
  }

  protected scheduleMeasure(): void {
    if (!this.tour.active() || typeof window === 'undefined') return;
    if (this.rafId !== null) {
      cancelAnimationFrame(this.rafId);
    }
    this.rafId = requestAnimationFrame(() => {
      this.rafId = null;
      this.measureCurrentStep(this.tour.currentStep().target, false);
    });
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (!this.tour.active()) return;
    if (event.key === 'Escape') {
      event.preventDefault();
      this.tour.skip();
      return;
    }

    const isRtl = typeof document !== 'undefined' && document.documentElement.dir === 'rtl';
    if (event.key === 'ArrowRight') {
      event.preventDefault();
      if (isRtl) this.tour.prev();
      else this.tour.next();
    } else if (event.key === 'ArrowLeft') {
      event.preventDefault();
      if (isRtl) this.tour.next();
      else this.tour.prev();
    }
  }

  private measureCurrentStep(target: string | null, allowScroll: boolean): void {
    if (!target || typeof document === 'undefined') {
      this.targetRect.set(null);
      return;
    }

    const el = document.querySelector<HTMLElement>(`[data-tour="${target}"]`);
    if (!el) {
      this.targetRect.set(null);
      return;
    }

    if (allowScroll) {
      const initial = el.getBoundingClientRect();
      if (initial.top < 0 || initial.bottom > window.innerHeight) {
        el.scrollIntoView({ behavior: 'smooth', block: 'center' });
        setTimeout(() => this.applyRect(el), 220);
        return;
      }
    }

    this.applyRect(el);
  }

  private applyRect(el: HTMLElement): void {
    const r = el.getBoundingClientRect();
    if (r.width === 0 || r.height === 0) {
      this.targetRect.set(null);
      return;
    }

    this.targetRect.set({
      top: Math.max(0, r.top - SPOTLIGHT_PAD),
      left: Math.max(0, r.left - SPOTLIGHT_PAD),
      width: r.width + SPOTLIGHT_PAD * 2,
      height: r.height + SPOTLIGHT_PAD * 2,
    });
  }
}
