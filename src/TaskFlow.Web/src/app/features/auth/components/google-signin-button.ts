import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  NgZone,
  effect,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { AuthApi } from '../../../core/api/auth.api';
import { TranslationService } from '../../../core/i18n/translation.service';
import { ThemeStore } from '../../../core/theme/theme.store';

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
      <div class="mt-6">
        <div class="flex items-center gap-3 mb-4">
          <span class="h-px flex-1 bg-line" aria-hidden="true"></span>
          <span class="text-xs text-slate font-medium">{{ i18n.t('orContinueWith') }}</span>
          <span class="h-px flex-1 bg-line" aria-hidden="true"></span>
        </div>
        <div
          #btnContainer
          class="flex justify-center min-h-[40px]"
          [class.opacity-50]="disabled()"
          [class.pointer-events-none]="disabled()"
        ></div>
      </div>
    }
  `,
})
export class GoogleSignInButton {
  private readonly authApi = inject(AuthApi);
  private readonly ngZone = inject(NgZone);
  private readonly theme = inject(ThemeStore);
  protected readonly i18n = inject(TranslationService);

  readonly mode = input<'signin' | 'signup'>('signin');
  readonly disabled = input(false);
  readonly credential = output<string>();

  private readonly btnContainer = viewChild<ElementRef<HTMLElement>>('btnContainer');
  protected readonly clientId = signal<string | null>(null);
  private readonly gsiReady = signal(false);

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

    effect(() => {
      const id = this.clientId();
      const ready = this.gsiReady();
      const container = this.btnContainer()?.nativeElement;
      const lang = this.i18n.lang();
      const selectedTheme = this.theme.theme();
      const isDark =
        selectedTheme === 'dark' ||
        (selectedTheme === 'system' &&
          typeof window !== 'undefined' &&
          window.matchMedia?.('(prefers-color-scheme: dark)').matches);

      if (!id || !ready || !container || !window.google?.accounts?.id) return;

      window.google.accounts.id.initialize({
        client_id: id,
        auto_select: false,
        callback: (response) => {
          if (response.credential) {
            this.ngZone.run(() => this.credential.emit(response.credential));
          }
        },
      });

      container.innerHTML = '';
      const width = Math.min(384, Math.max(240, container.parentElement?.clientWidth ?? 360));
      window.google.accounts.id.renderButton(container, {
        theme: isDark ? 'filled_black' : 'outline',
        size: 'large',
        shape: 'rectangular',
        text: this.mode() === 'signup' ? 'signup_with' : 'continue_with',
        width,
        locale: lang,
      });
    });
  }
}
