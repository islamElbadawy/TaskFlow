import { ChangeDetectionStrategy, Component, effect, inject, input } from '@angular/core';
import { Router } from '@angular/router';
import { TasksApi } from '../../core/api/tasks.api';
import { AppSkeleton } from '../../shared/ui/skeleton';

@Component({
  selector: 'app-task-redirect-page',
  imports: [AppSkeleton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<app-skeleton kind="task" />`,
})
export class TaskRedirectPage {
  readonly id = input.required<string>();
  private readonly tasksApi = inject(TasksApi);
  private readonly router = inject(Router);

  constructor() {
    effect(() => {
      const taskId = this.id();
      if (!taskId) return;
      this.tasksApi.getById(taskId).subscribe({
        next: (task) => {
          void this.router.navigate(['/teams', task.teamId, 'tasks', task.id], { replaceUrl: true });
        },
        error: () => {
          void this.router.navigate(['/dashboard'], { replaceUrl: true });
        },
      });
    });
  }
}
