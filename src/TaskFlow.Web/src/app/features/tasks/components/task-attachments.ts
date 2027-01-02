import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
} from '@angular/core';
import { LucideDownload, LucideFileText, LucidePaperclip, LucideTrash2, LucideX } from '@lucide/angular';
import { finalize } from 'rxjs';
import { MediaApi } from '../../../core/api/media.api';
import { TaskAttachment } from '../../../core/api/models';
import { ApiError } from '../../../core/http/api-error';
import { DateFmtPipe } from '../../../core/i18n/date-fmt.pipe';
import { RelTimePipe } from '../../../core/i18n/rel-time.pipe';
import { TranslationService } from '../../../core/i18n/translation.service';
import { ToastService } from '../../../core/toast/toast.service';
import { AppButton } from '../../../shared/ui/button';
import { ConfirmDialogService } from '../../../shared/ui/confirm-dialog';

@Component({
  selector: 'app-task-attachments',
  imports: [AppButton, DateFmtPipe, RelTimePipe, LucidePaperclip, LucideFileText, LucideDownload, LucideTrash2, LucideX],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="mt-10 max-w-[68ch]">
      <div class="flex items-center justify-between gap-3 flex-wrap mb-3">
        <h2 class="text-lg font-bold inline-flex items-center gap-2">
          <svg lucidePaperclip class="size-4 text-slate" [strokeWidth]="2" aria-hidden="true"></svg>
          <span>{{ i18n.dict().attachmentsCount(attachments().length) }}</span>
        </h2>

        <div>
          <input
            #fileInput
            type="file"
            accept="image/png,image/jpeg,image/webp,application/pdf"
            class="sr-only"
            (change)="onFileSelected($event)"
          />
          <app-button
            variant="quiet"
            size="sm"
            [busy]="uploading()"
            (click)="fileInput.click()"
          >
            {{ i18n.t('uploadAttachment') }}
          </app-button>
        </div>
      </div>

      <p class="text-slate text-[12px] mb-3">{{ i18n.t('attachmentHint') }}</p>

      <div
        class="rounded-2xl border border-dashed transition-colors p-3"
        [class.border-flow]="dragOver()"
        [class.bg-flow/5]="dragOver()"
        [class.border-line]="!dragOver()"
        (dragover)="onDragOver($event)"
        (dragleave)="dragOver.set(false)"
        (drop)="onDrop($event)"
      >
        @if (loading() && attachments().length === 0) {
          <p class="text-slate text-sm py-3 text-center">{{ i18n.t('loading') }}</p>
        } @else if (attachments().length === 0) {
          <p class="text-slate text-sm py-4 text-center">{{ i18n.t('noAttachments') }}</p>
        } @else {
          <ul class="grid sm:grid-cols-2 gap-3">
            @for (att of attachments(); track att.id) {
              <li class="bg-panel border border-line rounded-xl p-2.5 flex items-center gap-3 min-w-0">
                @if (att.isImage) {
                  <button
                    type="button"
                    class="size-12 rounded-lg bg-sunk overflow-hidden shrink-0 cursor-pointer border border-line"
                    [attr.aria-label]="i18n.t('preview') + ': ' + att.fileName"
                    (click)="openPreview(att)"
                  >
                    @if (thumbUrl(att.id); as url) {
                      <img [src]="url" [alt]="att.fileName" class="size-full object-cover" />
                    }
                  </button>
                } @else {
                  <div class="size-12 rounded-lg bg-sunk grid place-items-center shrink-0 text-heat border border-line">
                    <svg lucideFileText class="size-5" [strokeWidth]="1.8" aria-hidden="true"></svg>
                  </div>
                }

                <div class="min-w-0 flex-1">
                  <p class="text-[13px] font-bold truncate" [title]="att.fileName">
                    <bdi>{{ att.fileName }}</bdi>
                  </p>
                  <p class="text-[11px] text-slate flex items-center gap-1.5 flex-wrap mt-0.5 num">
                    <span>{{ formatSize(att.compressedSizeBytes ?? att.uploadedSizeBytes) }}</span>
                    @if (att.processingStatus === 'Ready' && att.isImage && att.mimeType === 'image/webp') {
                      <span class="px-1.5 py-0 rounded bg-flow/15 text-flow font-bold text-[10px]">WebP</span>
                    } @else if (att.processingStatus === 'Pending' || att.processingStatus === 'Processing') {
                      <span class="text-amber">{{ i18n.t('attachmentOptimizing') }}</span>
                    } @else if (att.processingStatus === 'Failed') {
                      <span class="text-heat">{{ i18n.t('attachmentFailed') }}</span>
                    }
                  </p>
                  <p
                    class="text-[11px] text-slate truncate mt-0.5"
                    [title]="att.createdAt | dateFmt: { dateStyle: 'medium', timeStyle: 'short' }"
                  >
                    <bdi>{{ i18n.dict().uploadedBy(att.uploadedByName) }}</bdi> · {{ att.createdAt | relTime }}
                  </p>
                </div>

                <div class="flex items-center gap-1 shrink-0">
                  <button
                    type="button"
                    class="tf-transition size-8 grid place-items-center rounded-lg text-slate hover:text-ink hover:bg-ink/5 cursor-pointer"
                    [title]="i18n.t('download')"
                    [attr.aria-label]="i18n.t('download') + ' ' + att.fileName"
                    (click)="onDownload(att)"
                  >
                    <svg lucideDownload class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
                  </button>
                  @if (canDelete(att)) {
                    <button
                      type="button"
                      class="tf-transition size-8 grid place-items-center rounded-lg text-slate hover:text-heat hover:bg-heat/10 cursor-pointer"
                      [title]="i18n.t('delete')"
                      [attr.aria-label]="i18n.t('delete') + ' ' + att.fileName"
                      (click)="onDelete(att)"
                    >
                      <svg lucideTrash2 class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
                    </button>
                  }
                </div>
              </li>
            }
          </ul>
        }
      </div>

      @if (previewItem(); as item) {
        <div
          class="fixed inset-0 z-50 bg-ink/70 backdrop-blur-xs grid place-items-center p-4"
          role="dialog"
          aria-modal="true"
          tabindex="-1"
          (click)="closePreview()"
          (keydown.escape)="closePreview()"
        >
          <div
            class="bg-panel border border-line rounded-2xl max-w-4xl max-h-[90vh] w-full overflow-hidden shadow-2xl flex flex-col"
            role="document"
            tabindex="0"
            (click)="$event.stopPropagation()"
            (keydown)="$event.stopPropagation()"
          >
            <div class="flex items-center justify-between gap-3 px-4 py-3 border-b border-line">
              <p class="font-bold text-sm truncate"><bdi>{{ item.fileName }}</bdi></p>
              <div class="flex items-center gap-2 shrink-0">
                <app-button variant="quiet" size="sm" (click)="onDownload(item)">
                  <svg lucideDownload class="size-4" [strokeWidth]="1.8" aria-hidden="true"></svg>
                  <span>{{ i18n.t('download') }}</span>
                </app-button>
                <button
                  type="button"
                  class="size-8 grid place-items-center rounded-lg text-slate hover:text-ink hover:bg-ink/5 cursor-pointer"
                  [attr.aria-label]="i18n.t('close')"
                  (click)="closePreview()"
                >
                  <svg lucideX class="size-5" [strokeWidth]="2" aria-hidden="true"></svg>
                </button>
              </div>
            </div>
            <div class="p-4 overflow-auto grid place-items-center bg-sunk/40 min-h-[240px]">
              @if (previewUrl(); as url) {
                <img [src]="url" [alt]="item.fileName" class="max-h-[75vh] max-w-full rounded-lg object-contain" />
              } @else {
                <p class="text-slate text-sm">{{ i18n.t('loading') }}</p>
              }
            </div>
          </div>
        </div>
      }
    </div>
  `,
})
export class TaskAttachmentsComponent {
  readonly teamId = input.required<string>();
  readonly taskId = input.required<string>();
  readonly currentUserId = input<string | null>(null);
  readonly canEditTask = input(false);
  readonly changed = output<void>();

  protected readonly i18n = inject(TranslationService);
  private readonly mediaApi = inject(MediaApi);
  private readonly toast = inject(ToastService);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly attachments = signal<TaskAttachment[]>([]);
  protected readonly loading = signal(false);
  protected readonly uploading = signal(false);
  protected readonly dragOver = signal(false);
  protected readonly previewItem = signal<TaskAttachment | null>(null);
  protected readonly previewUrl = signal<string | null>(null);

  private readonly thumbUrls = signal<Record<string, string>>({});
  private pollTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    effect(() => {
      const teamId = this.teamId();
      const taskId = this.taskId();
      if (teamId && taskId) {
        untracked(() => {
          if (this.pollTimer) {
            clearTimeout(this.pollTimer);
            this.pollTimer = null;
          }
          this.clearThumbUrls();
          this.load(teamId, taskId);
        });
      }
    });

    this.destroyRef.onDestroy(() => {
      if (this.pollTimer) clearTimeout(this.pollTimer);
      this.clearThumbUrls();
      this.revokePreviewUrl();
    });
  }

  protected thumbUrl(id: string): string | null {
    return this.thumbUrls()[id] ?? null;
  }

  protected canDelete(att: TaskAttachment): boolean {
    return this.canEditTask() || (this.currentUserId() !== null && att.uploadedById === this.currentUserId());
  }

  protected formatSize(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
  }

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (file) this.uploadFile(file);
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(true);
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(false);
    const file = event.dataTransfer?.files?.[0];
    if (file) this.uploadFile(file);
  }

  protected openPreview(att: TaskAttachment): void {
    this.revokePreviewUrl();
    this.previewItem.set(att);
    this.mediaApi.fetchAttachmentBlob(this.teamId(), this.taskId(), att.id, 'full').subscribe({
      next: (blob) => {
        if (this.previewItem()?.id === att.id) {
          this.previewUrl.set(URL.createObjectURL(blob));
        }
      },
      error: () => {
        this.toast.error(this.i18n.t('genericError'));
        this.closePreview();
      },
    });
  }

  protected closePreview(): void {
    this.previewItem.set(null);
    this.revokePreviewUrl();
  }

  protected onDownload(att: TaskAttachment): void {
    this.mediaApi.fetchAttachmentBlob(this.teamId(), this.taskId(), att.id, 'full').subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = att.fileName;
        a.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
      },
      error: (err: unknown) => {
        this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
      },
    });
  }

  protected async onDelete(att: TaskAttachment): Promise<void> {
    const ok = await this.confirmDialog.confirm({
      title: this.i18n.t('deleteAttachmentTitle'),
      body: this.i18n.dict().deleteAttachmentBody(att.fileName),
      confirmLabel: this.i18n.t('delete'),
      danger: true,
    });
    if (!ok) return;

    this.mediaApi.deleteTaskAttachment(this.teamId(), this.taskId(), att.id).subscribe({
      next: () => {
        this.attachments.update((list) => list.filter((x) => x.id !== att.id));
        const existing = this.thumbUrls()[att.id];
        if (existing) {
          URL.revokeObjectURL(existing);
          this.thumbUrls.update((m) => {
            const copy = { ...m };
            delete copy[att.id];
            return copy;
          });
        }
        this.toast.info(this.i18n.t('attachmentDeleted'));
        this.changed.emit();
      },
      error: (err: unknown) => {
        this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
      },
    });
  }

  private uploadFile(file: File): void {
    if (this.uploading()) return;
    const isPdf = file.type === 'application/pdf' || file.name.toLowerCase().endsWith('.pdf');
    const isImg = ['image/png', 'image/jpeg', 'image/jpg', 'image/webp'].includes(file.type.toLowerCase());
    if (file.type && !isPdf && !isImg) {
      this.toast.error(this.i18n.t('attachmentInvalidType'));
      return;
    }
    const maxBytes = isPdf ? 10 * 1024 * 1024 : 5 * 1024 * 1024;
    if (file.size > maxBytes) {
      this.toast.error(this.i18n.t('attachmentTooLarge'));
      return;
    }

    const teamId = this.teamId();
    const taskId = this.taskId();
    this.uploading.set(true);
    this.mediaApi
      .uploadTaskAttachment(teamId, taskId, file)
      .pipe(finalize(() => this.uploading.set(false)))
      .subscribe({
        next: (created) => {
          this.attachments.update((list) => [created, ...list]);
          if (created.isImage) {
            this.loadThumb(teamId, taskId, created.id);
            this.schedulePendingRefresh(teamId, taskId);
          }
          this.toast.info(this.i18n.t('attachmentUploaded'));
          this.changed.emit();
        },
        error: (err: unknown) => {
          this.toast.error(err instanceof ApiError ? err.detail : this.i18n.t('genericError'));
        },
      });
  }

  private load(teamId: string, taskId: string): void {
    this.loading.set(true);
    this.mediaApi
      .listTaskAttachments(teamId, taskId)
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (items) => {
          const list = Array.isArray(items) ? items : [];
          this.attachments.set(list);
          for (const item of list) {
            if (item.isImage && !this.thumbUrls()[item.id]) {
              this.loadThumb(teamId, taskId, item.id);
            }
          }
          if (list.some((i) => i.processingStatus === 'Pending' || i.processingStatus === 'Processing')) {
            this.schedulePendingRefresh(teamId, taskId);
          }
        },
        error: () => {
          // Task page handles task-level errors.
        },
      });
  }

  private loadThumb(teamId: string, taskId: string, attachmentId: string): void {
    this.mediaApi.fetchAttachmentBlob(teamId, taskId, attachmentId, 'thumb').subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        this.thumbUrls.update((m) => ({ ...m, [attachmentId]: url }));
      },
      error: () => {
        // Leave placeholder silently.
      },
    });
  }

  private schedulePendingRefresh(teamId: string, taskId: string, attempt = 0): void {
    if (this.pollTimer) clearTimeout(this.pollTimer);
    this.pollTimer = setTimeout(() => {
      this.mediaApi.listTaskAttachments(teamId, taskId).subscribe({
        next: (items) => {
          const list = Array.isArray(items) ? items : [];
          this.attachments.set(list);
          for (const item of list) {
            if (item.isImage && !this.thumbUrls()[item.id]) {
              this.loadThumb(teamId, taskId, item.id);
            }
          }
          if (
            attempt < 5 &&
            list.some((i) => i.processingStatus === 'Pending' || i.processingStatus === 'Processing')
          ) {
            this.schedulePendingRefresh(teamId, taskId, attempt + 1);
          }
        },
      });
    }, 1500);
  }

  private clearThumbUrls(): void {
    const urls = Object.values(this.thumbUrls());
    if (urls.length === 0) return;
    for (const url of urls) {
      URL.revokeObjectURL(url);
    }
    this.thumbUrls.set({});
  }

  private revokePreviewUrl(): void {
    const current = this.previewUrl();
    if (current) {
      URL.revokeObjectURL(current);
      this.previewUrl.set(null);
    }
  }
}
