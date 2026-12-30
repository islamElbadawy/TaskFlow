import { TeamMember, TeamRole } from '../api/models';
import {
  canCreateTask,
  canDeleteComment,
  canDeleteTask,
  canEditComment,
  canEditTask,
  canFilterByAssignee,
  canManageTeam,
  canMoveTask,
  isLastActiveTeamAdmin,
} from './permissions';

const makeMember = (
  userId: string,
  role: TeamRole,
  isActive = true,
): Pick<TeamMember, 'userId' | 'role' | 'isActive'> => ({
  userId,
  role,
  isActive,
});

describe('permissions (team-scoped)', () => {
  const admin = makeMember('a1', 'Admin');
  const manager = makeMember('m1', 'Manager');
  const creator = makeMember('u1', 'Member');
  const assignee = makeMember('u2', 'Member');
  const outsider = makeMember('u3', 'Member');
  const task = { createdById: creator.userId, assignedToId: assignee.userId };

  it('allows only team Manager and Admin to create tasks and filter by assignee', () => {
    expect(canCreateTask('Admin')).toBe(true);
    expect(canCreateTask('Manager')).toBe(true);
    expect(canCreateTask('Member')).toBe(false);
    expect(canCreateTask(null)).toBe(false);

    expect(canFilterByAssignee('Admin')).toBe(true);
    expect(canFilterByAssignee('Manager')).toBe(true);
    expect(canFilterByAssignee('Member')).toBe(false);
    expect(canManageTeam('Admin')).toBe(true);
    expect(canManageTeam('Manager')).toBe(false);
  });

  it('allows creator, team Manager, and team Admin to edit a task', () => {
    expect(canEditTask(task, creator.userId, 'Member')).toBe(true);
    expect(canEditTask(task, manager.userId, 'Manager')).toBe(true);
    expect(canEditTask(task, admin.userId, 'Admin')).toBe(true);
    expect(canEditTask(task, assignee.userId, 'Member')).toBe(false);
    expect(canEditTask(task, outsider.userId, 'Member')).toBe(false);
    expect(canEditTask(task, null, 'Admin')).toBe(false);
    expect(canEditTask(task, admin.userId, null)).toBe(false);
  });

  it('allows assignee to move a task in addition to editors', () => {
    expect(canMoveTask(task, assignee.userId, 'Member')).toBe(true);
    expect(canMoveTask(task, creator.userId, 'Member')).toBe(true);
    expect(canMoveTask(task, manager.userId, 'Manager')).toBe(true);
    expect(canMoveTask(task, admin.userId, 'Admin')).toBe(true);
    expect(canMoveTask(task, outsider.userId, 'Member')).toBe(false);
  });

  it('allows only creator and team Admin to delete a task', () => {
    expect(canDeleteTask(task, creator.userId, 'Member')).toBe(true);
    expect(canDeleteTask(task, admin.userId, 'Admin')).toBe(true);
    expect(canDeleteTask(task, manager.userId, 'Manager')).toBe(false);
    expect(canDeleteTask(task, assignee.userId, 'Member')).toBe(false);
  });

  it('enforces comment edit (author only) and delete (author or team Admin)', () => {
    const comment = { userId: creator.userId };
    expect(canEditComment(comment, creator.userId)).toBe(true);
    expect(canEditComment(comment, admin.userId)).toBe(false);
    expect(canDeleteComment(comment, creator.userId, 'Member')).toBe(true);
    expect(canDeleteComment(comment, admin.userId, 'Admin')).toBe(true);
    expect(canDeleteComment(comment, manager.userId, 'Manager')).toBe(false);
  });

  it('enforces last active team Admin rule', () => {
    const all = [admin, manager, creator];
    expect(isLastActiveTeamAdmin(admin, all)).toBe(true);
    expect(isLastActiveTeamAdmin(manager, all)).toBe(false);
    expect(isLastActiveTeamAdmin(admin, [...all, makeMember('a2', 'Admin')])).toBe(false);
    expect(isLastActiveTeamAdmin(admin, [...all, makeMember('a2', 'Admin', false)])).toBe(true);
  });
});
