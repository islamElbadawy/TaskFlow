import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  NgZone,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { AuthApi } from '../../../core/api/auth.api';
import { TranslationService } from '../../../core/i18n/translation.service';

interface GoogleCredentialResponse {
  credential: string;
}

interface GoogleAccountsId {
  initialize(config: {
    client_id: string;
    callback: (response: GoogleCredentialResponse) => void;
    auto_select?: boolean;
  }): void;
  renderButton(
    parent: HTMLElement,
    options: {
      theme?: 'outline' | 'filled_black' | 'filled_blue';
      size?: 'large' | 'medium' | 'small';
      shape?: 'rectangular' | 'pill';
      text?: 'signin_with' | 'signup_with' | 'continue_with';
      width?: number;
      locale?: string;
    },
  ): void;
}

declare global {
  interface Window {
    google?: {
      accounts?: {
        id?: GoogleAccountsId;
      };
    };
  }
}

let gsiScriptPromise: Promise<void> | null = null;

function loadGsiScript(): Promise<void> {
  if (typeof window === 'undefined') return Promise.resolve();
  if (window.google?.accounts?.id) return Promise.resolve();
  if (gsiScriptPromise) return gsiScriptPromise;

  gsiScriptPromise = new Promise<void>((resolve, reject) => {
    const existing = document.querySelector<HTMLScriptElement>(
      'script[src="https://accounts.google.com/gsi/client"]',
    );
    if (existing) {
      existing.addEventListener('load', () => resolve(), { once: true });
      existing.addEventListener('error', () => reject(new Error('Failed to load Google script')), {
        once: true,
      });
      return;
    }

    const script = document.createElement('script');
    script.src = 'https://accounts.google.com/gsi/client';
    script.async = true;
    script.defer = true;
    script.onload = () => resolve();
    script.onerror = () => {
      gsiScriptPromise = null;
      reject(new Error('Failed to load Google script'));
    };
    document.head.appendChild(script);
  });

  return gsiScriptPromise;
}

@Component({
  selector: 'app-google-signin-button',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (clientId()) {
      <div class="mt-5">
        <div class="flex items-center gap-3 mb-4">
          <span class="h-px flex-1 bg-line" aria-hidden="true"></span>
          <span class="text-xs text-slate font-medium">{{ i18n.t('orContinueWith') }}</span>
          <span class="h-px flex-1 bg-line" aria-hidden="true"></span>
        </div>

        <div
          #wrap
          class="group tf-transition relative h-10 w-full rounded-[var(--radius-control)] border border-line bg-panel hover:bg-sunk/70 hover:border-slate/45 active:scale-[0.98] focus-within:outline-2 focus-within:outline-flow focus-within:outline-offset-2 overflow-hidden cursor-pointer"
          [class.opacity-50]="disabled() || !gsiReady()"
          [class.pointer-events-none]="disabled() || !gsiReady()"
        >
          <!-- Visual button styled with Taskaty design tokens -->
          <div
            aria-hidden="true"
            class="pointer-events-none flex items-center justify-center gap-2.5 h-full w-full px-4 text-[14px] font-bold text-ink select-none"
          >
            <svg viewBox="0 0 24 24" class="size-[18px] shrink-0" aria-hidden="true">
              <path
                fill="#4285F4"
                d="M23.49 12.27c0-.79-.07-1.54-.19-2.27H12v4.51h6.47c-.29 1.48-1.14 2.73-2.4 3.58v3h3.86c2.26-2.09 3.56-5.17 3.56-8.82z"
              />
              <path
                fill="#34A853"
                d="M12 24c3.24 0 5.95-1.08 7.93-2.91l-3.86-3c-1.08.72-2.45 1.16-4.07 1.16-3.13 0-5.78-2.11-6.73-4.96H1.29v3.09C3.26 21.3 7.31 24 12 24z"
              />
              <path
                fill="#FBBC05"
                d="M5.27 14.29c-.25-.72-.38-1.49-.38-2.29s.14-1.57.38-2.29V6.62H1.29C.47 8.24 0 10.06 0 12s.47 3.76 1.29 5.38l3.98-3.09z"
              />
              <path
                fill="#EA4335"
                d="M12 4.75c1.77 0 3.35.61 4.6 1.8l3.42-3.42C17.95 1.19 15.24 0 12 0 7.31 0 3.26 2.7 1.29 6.62l3.98 3.09c.95-2.85 3.6-4.96 6.73-4.96z"
              />
            </svg>
            <span class="truncate">
              {{ mode() === 'signup' ? i18n.t('signUpWithGoogle') : i18n.t('continueWithGoogle') }}
            </span>
          </div>

          <!-- Official Google Identity Services button overlay (full clickable surface) -->
          <div
            #btnContainer
            class="absolute inset-0 z-10 flex items-center justify-center opacity-[0.001] [&>div]:w-full [&_iframe]:!w-full [&_iframe]:!h-10 cursor-pointer"
          ></div>
        </div>
      </div>
    }
  `,
})
export class GoogleSignInButton {
  private readonly authApi = inject(AuthApi);
  private readonly ngZone = inject(NgZone);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly i18n = inject(TranslationService);

  readonly mode = input<'signin' | 'signup'>('signin');
  readonly disabled = input(false);
  readonly credential = output<string>();

  private readonly wrap = viewChild<ElementRef<HTMLElement>>('wrap');
  private readonly btnContainer = viewChild<ElementRef<HTMLElement>>('btnContainer');
  protected readonly clientId = signal<string | null>(null);
  protected readonly gsiReady = signal(false);

  private lastRenderedWidth = 0;
  private resizeObserver: ResizeObserver | null = null;

  constructor() {
    this.authApi.getProviders().subscribe({
      next: (providers) => {
        if (providers.google.enabled && providers.google.clientId) {
          this.clientId.set(providers.google.clientId);
          void loadGsiScript()
            .then(() => this.gsiReady.set(true))
            .catch(() => this.clientId.set(null));
        }
      },
      error: () => this.clientId.set(null),
    });

    this.destroyRef.onDestroy(() => {
      this.resizeObserver?.disconnect();
      this.resizeObserver = null;
    });

    effect(() => {
      const id = this.clientId();
      const ready = this.gsiReady();
      const lang = this.i18n.lang();
      const mode = this.mode();
      const wrapEl = this.wrap()?.nativeElement;
      const container = this.btnContainer()?.nativeElement;

      if (!id || !ready || !wrapEl || !container) return;

      untracked(() => {
        this.renderOfficialButton(id, wrapEl, container, lang, mode);

        if (typeof ResizeObserver !== 'undefined' && !this.resizeObserver) {
          this.resizeObserver = new ResizeObserver(() => {
            const nextWidth = this.measureWidth(wrapEl);
            if (Math.abs(nextWidth - this.lastRenderedWidth) > 8) {
              this.renderOfficialButton(id, wrapEl, container, this.i18n.lang(), this.mode());
            }
          });
          this.resizeObserver.observe(wrapEl);
        }
      });
    });
  }

  private measureWidth(wrapEl: HTMLElement): number {
    return Math.min(400, Math.max(240, Math.round(wrapEl.clientWidth || 384)));
  }

  private renderOfficialButton(
    clientId: string,
    wrapEl: HTMLElement,
    container: HTMLElement,
    lang: string,
    mode: 'signin' | 'signup',
  ): void {
    const gsi = window.google?.accounts?.id;
    if (!gsi) return;

    gsi.initialize({
      client_id: clientId,
      auto_select: false,
      callback: (response) => {
        if (response.credential) {
          this.ngZone.run(() => this.credential.emit(response.credential));
        }
      },
    });

    const width = this.measureWidth(wrapEl);
    this.lastRenderedWidth = width;
    container.innerHTML = '';
    gsi.renderButton(container, {
      theme: 'outline',
      size: 'large',
      shape: 'rectangular',
      text: mode === 'signup' ? 'signup_with' : 'continue_with',
      width,
      locale: lang,
    });
  }
}
