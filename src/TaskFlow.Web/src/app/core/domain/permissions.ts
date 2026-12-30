import { Comment, Task, TaskListItem, TeamMember, TeamRole } from '../api/models';

type TaskLike = Pick<Task | TaskListItem, 'createdById' | 'assignedToId'>;

export function canCreateTask(role: TeamRole | null): boolean {
  return role === 'Admin' || role === 'Manager';
}

export function canManageTeam(role: TeamRole | null): boolean {
  return role === 'Admin';
}

export function canFilterByAssignee(role: TeamRole | null): boolean {
  return role === 'Admin' || role === 'Manager';
}

export function canEditTask(
  task: TaskLike,
  userId: string | null,
  role: TeamRole | null,
): boolean {
  if (!userId || !role) return false;
  if (role === 'Admin' || role === 'Manager') return true;
  return task.createdById === userId;
}

export function canMoveTask(
  task: TaskLike,
  userId: string | null,
  role: TeamRole | null,
): boolean {
  if (!userId || !role) return false;
  if (canEditTask(task, userId, role)) return true;
  return task.assignedToId === userId;
}

export function canDeleteTask(
  task: TaskLike,
  userId: string | null,
  role: TeamRole | null,
): boolean {
  if (!userId || !role) return false;
  return role === 'Admin' || task.createdById === userId;
}

export function canEditComment(comment: Pick<Comment, 'userId'>, userId: string | null): boolean {
  if (!userId) return false;
  return comment.userId === userId;
}

export function canDeleteComment(
  comment: Pick<Comment, 'userId'>,
  userId: string | null,
  role: TeamRole | null,
): boolean {
  if (!userId || !role) return false;
  return role === 'Admin' || comment.userId === userId;
}

export function isLastActiveTeamAdmin(
  target: Pick<TeamMember, 'role' | 'isActive'>,
  members: readonly Pick<TeamMember, 'role' | 'isActive'>[],
): boolean {
  if (target.role !== 'Admin' || !target.isActive) return false;
  return members.filter((m) => m.role === 'Admin' && m.isActive).length <= 1;
}
