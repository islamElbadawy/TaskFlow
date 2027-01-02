import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { LucideArrowRight, LucideClock, LucidePaperclip } from '@lucide/angular';
import { TaskActivity, TaskStatus } from '../../../core/api/models';
import { DateFmtPipe } from '../../../core/i18n/date-fmt.pipe';
import { RelTimePipe } from '../../../core/i18n/rel-time.pipe';
import { TranslationService } from '../../../core/i18n/translation.service';
import { AppAvatar } from '../../../shared/ui/avatar';
import { AppButton } from '../../../shared/ui/button';

@Component({
  selector: 'app-task-history',
  imports: [
    AppAvatar,
    AppButton,
    DateFmtPipe,
    RelTimePipe,
    LucideClock,
    LucideArrowRight,
    LucidePaperclip,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="mt-12 max-w-[68ch]">
      <h2 class="text-lg font-bold inline-flex items-center gap-2 mb-4">
        <svg lucideClock class="size-4 text-slate" [strokeWidth]="2" aria-hidden="true"></svg>
        <span>{{ i18n.dict().historyCount(totalCount()) }}</span>
      </h2>

      @if (activities().length === 0) {
        <p class="text-slate text-sm">{{ i18n.t('noHistoryYet') }}</p>
      } @else {
        <ol class="space-y-4 border-s-2 border-line ps-6">
          @for (item of activities(); track item.id) {
            <li class="relative">
              <span
                class="absolute -start-[31px] top-2 size-3 rounded-full bg-panel border-2"
                [class.border-flow]="item.action === 'StatusChanged' || item.action === 'TaskCreated'"
                [class.border-amber]="item.action === 'AttachmentUploaded'"
                [class.border-heat]="item.action === 'AttachmentDeleted'"
                [class.border-slate]="item.action !== 'StatusChanged' && item.action !== 'TaskCreated' && item.action !== 'AttachmentUploaded' && item.action !== 'AttachmentDeleted'"
                aria-hidden="true"
              ></span>

              <div class="flex items-start gap-2.5 text-[14px]">
                <app-avatar
                  [name]="item.actorName"
                  [avatarUrl]="item.actorAvatarUrl"
                  size="sm"
                  class="mt-0.5"
                />
                <div class="min-w-0 flex-1">
                  <div class="flex items-center gap-1.5 flex-wrap leading-snug">
                    <span class="font-bold"><bdi>{{ item.actorName }}</bdi></span>

                    @if (item.action === 'StatusChanged') {
                      <span class="text-slate">{{ i18n.t('historyMovedStatus') }}</span>
                      @if (item.fromValue) {
                        <span [class]="statusPillClass(item.fromValue)">
                          {{ statusLabel(item.fromValue) }}
                        </span>
                      }
                      <svg
                        lucideArrowRight
                        class="size-3.5 text-slate shrink-0 rtl:-scale-x-100"
                        [strokeWidth]="2"
                        aria-hidden="true"
                      ></svg>
                      @if (item.toValue) {
                        <span [class]="statusPillClass(item.toValue)">
                          {{ statusLabel(item.toValue) }}
                        </span>
                      }
                    } @else if (item.action === 'AttachmentUploaded') {
                      <span class="text-slate">{{ i18n.t('historyUploadedAttachment') }}</span>
                      <span class="inline-flex items-center gap-1 px-2 py-0.5 rounded-md bg-sunk border border-line text-xs font-medium max-w-full">
                        <svg lucidePaperclip class="size-3 text-slate shrink-0" [strokeWidth]="2" aria-hidden="true"></svg>
                        <bdi class="truncate">{{ item.toValue }}</bdi>
                      </span>
                    } @else if (item.action === 'AttachmentDeleted') {
                      <span class="text-slate">{{ i18n.t('historyDeletedAttachment') }}</span>
                      <span class="inline-flex items-center gap-1 px-2 py-0.5 rounded-md bg-heat-soft text-heat text-xs font-medium line-through max-w-full">
                        <bdi class="truncate">{{ item.fromValue }}</bdi>
                      </span>
                    } @else {
                      <span class="text-slate">{{ describe(item) }}</span>
                    }
                  </div>

                  <p
                    class="text-xs text-slate mt-0.5"
                    [title]="item.createdAt | dateFmt: { dateStyle: 'medium', timeStyle: 'short' }"
                  >
                    {{ item.createdAt | relTime }} · {{ item.createdAt | dateFmt: { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' } }}
                  </p>
                </div>
              </div>
            </li>
          }
        </ol>

        @if (hasMore()) {
          <div class="mt-4">
            <app-button
              variant="quiet"
              size="sm"
              [busy]="loadingMore()"
              (click)="loadMore.emit()"
            >
              {{ i18n.t('loadOlderHistory') }}
            </app-button>
          </div>
        }
      }
    </div>
  `,
})
export class TaskHistoryComponent {
  readonly activities = input.required<TaskActivity[]>();
  readonly totalCount = input.required<number>();
  readonly hasMore = input(false);
  readonly loadingMore = input(false);
  readonly loadMore = output<void>();

  protected readonly i18n = inject(TranslationService);

  protected statusLabel(value: string): string {
    const d = this.i18n.dict();
    const s = value as TaskStatus;
    if (s === 'Todo') return d.statusTodo;
    if (s === 'InProgress') return d.statusInProgress;
    if (s === 'Done') return d.statusDone;
    return value;
  }

  protected statusPillClass(value: string): string {
    if (value === 'Done') {
      return 'px-2 py-0.5 rounded-full text-xs font-bold bg-flow/15 text-flow';
    }
    if (value === 'InProgress') {
      return 'px-2 py-0.5 rounded-full text-xs font-bold bg-amber/20 text-ink';
    }
    return 'px-2 py-0.5 rounded-full text-xs font-bold bg-sunk text-slate';
  }

  protected describe(item: TaskActivity): string {
    const d = this.i18n.dict();
    switch (item.action) {
      case 'TaskCreated':
        return d.historyCreated;
      case 'AssigneeChanged':
        if (item.fromValue && item.toValue) return d.historyReassigned(item.fromValue, item.toValue);
        if (item.toValue) return d.historyAssignedTo(item.toValue);
        if (item.fromValue) return d.historyUnassigned(item.fromValue);
        return d.historyUpdatedDetails;
      case 'PriorityChanged':
        return d.historyPriorityChanged(
          this.priorityLabel(item.fromValue),
          this.priorityLabel(item.toValue),
        );
      case 'DueDateChanged': {
        const from = item.fromValue ? this.formatShortDate(item.fromValue) : null;
        const to = item.toValue ? this.formatShortDate(item.toValue) : null;
        if (!from && to) return d.historyDueDateSet(to);
        if (from && !to) return d.historyDueDateCleared;
        if (from && to) return d.historyDueDateChanged(from, to);
        return d.historyUpdatedDetails;
      }
      case 'TaskUpdated':
      default:
        return d.historyUpdatedDetails;
    }
  }

  private priorityLabel(value: string | null): string {
    if (!value) return '';
    const d = this.i18n.dict();
    if (value === 'Low') return d.priorityLow;
    if (value === 'Medium') return d.priorityMedium;
    if (value === 'High') return d.priorityHigh;
    return value;
  }

  private formatShortDate(iso: string): string {
    const parsed = new Date(iso);
    if (Number.isNaN(parsed.getTime())) return iso;
    return new Intl.DateTimeFormat(this.i18n.dict().locale, {
      day: 'numeric',
      month: 'short',
      year: 'numeric',
    }).format(parsed);
  }
}
