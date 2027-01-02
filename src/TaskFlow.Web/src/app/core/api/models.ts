export type TaskStatus = 'Todo' | 'InProgress' | 'Done';
export type TaskPriority = 'Low' | 'Medium' | 'High';
export type TeamRole = 'Member' | 'Manager' | 'Admin';
export type NotificationType =
  | 'TaskAssigned'
  | 'TaskUpdated'
  | 'TaskCompleted'
  | 'CommentAdded'
  | 'DeadlineApproaching'
  | 'TeamMemberAdded'
  | 'TeamRoleChanged'
  | 'SystemAnnouncement'
  | 'TeamSuspended'
  | 'TeamReactivated'
  | 'Welcome';

export const TASK_STATUSES: readonly TaskStatus[] = ['Todo', 'InProgress', 'Done'];
export const TASK_PRIORITIES: readonly TaskPriority[] = ['Low', 'Medium', 'High'];
export const TEAM_ROLES: readonly TeamRole[] = ['Member', 'Manager', 'Admin'];

export interface ApiResult<T> {
  isSuccess: true;
  data: T;
}

export interface ProblemDetails {
  type?: string;
  title: string;
  status: number;
  detail?: string;
  errors?: Record<string, string[]>;
  traceId?: string;
}

export interface Paginated<T> {
  items: T[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export interface User {
  id: string;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  isActive: boolean;
  createdAt: string;
  hasPassword: boolean;
  isSuperAdmin: boolean;
  avatarUrl?: string | null;
}

export type AnnouncementAudience = 'AllActiveUsers' | 'TeamAdminsOnly';

export interface AdminTeam {
  id: string;
  name: string;
  isSuspended: boolean;
  suspensionReason: string | null;
  suspendedAt: string | null;
  memberCount: number;
  taskCount: number;
  createdAt: string;
  createdByUserId: string | null;
  createdByName: string | null;
  createdByEmail: string | null;
}

export interface AdminTeamMember {
  userId: string;
  fullName: string;
  email: string;
  role: TeamRole;
  isActive: boolean;
  isSuperAdmin: boolean;
  avatarUrl: string | null;
  joinedAt: string;
}

export interface AdminTeamDetail {
  id: string;
  name: string;
  description: string;
  isSuspended: boolean;
  suspensionReason: string | null;
  suspendedAt: string | null;
  suspendedByName: string | null;
  createdByUserId: string | null;
  createdByName: string | null;
  createdByEmail: string | null;
  memberCount: number;
  taskCount: number;
  createdAt: string;
  members: AdminTeamMember[];
}

export interface AdminUser {
  id: string;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  isActive: boolean;
  isSuperAdmin: boolean;
  hasPassword: boolean;
  hasGoogle: boolean;
  avatarUrl: string | null;
  teamCount: number;
  createdTeamsCount: number;
  createdAt: string;
}

export interface AuditLogEntry {
  id: string;
  actorUserId: string | null;
  actorName: string;
  actorEmail: string;
  action: string;
  targetType: string;
  targetId: string | null;
  targetLabel: string | null;
  details: string | null;
  createdAt: string;
}

export interface SystemAnnouncement {
  id: string;
  title: string;
  message: string;
  targetAudience: AnnouncementAudience;
  sendEmail: boolean;
  recipientCount: number;
  createdByName: string | null;
  createdAt: string;
}

export interface BroadcastAnnouncementRequest {
  title: string;
  message: string;
  targetAudience: AnnouncementAudience;
  sendEmail: boolean;
}

export interface AuthProviders {
  google: {
    enabled: boolean;
    clientId: string | null;
  };
}

export interface LoginResponse {
  token: string;
  user: User;
  expiresAt: string;
}

export interface StatusCounts {
  total: number;
  todo: number;
  inProgress: number;
  done: number;
}

export interface TeamSummary {
  id: string;
  name: string;
  description: string;
  myRole: TeamRole;
  memberCount: number;
  tasks: StatusCounts;
  overdueTasks: number;
  createdAt: string;
  isSuspended: boolean;
  suspensionReason: string | null;
}

export interface TeamDetail {
  id: string;
  name: string;
  description: string;
  createdByUserId: string | null;
  createdByName: string | null;
  myRole: TeamRole;
  memberCount: number;
  createdAt: string;
  updatedAt: string | null;
}

export interface TeamMember {
  userId: string;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  role: TeamRole;
  isActive: boolean;
  joinedAt: string;
  avatarUrl?: string | null;
}

export interface TeamDashboard {
  team: TeamDetail;
  tasks: StatusCounts;
  overdueTasks: number;
  dueSoonTasks: number;
  myAssignedTasks: StatusCounts;
  myOpenCreatedTasks: number;
  recentTasks: TaskListItem[];
}

export interface Task {
  id: string;
  teamId: string;
  teamName: string;
  title: string;
  description: string;
  status: TaskStatus;
  priority: TaskPriority;
  dueDate: string | null;
  createdById: string;
  createdByName: string;
  assignedToId: string | null;
  assignedToName: string | null;
  createdAt: string;
  updatedAt: string | null;
  commentsCount: number;
  position?: number;
  assignedToAvatarUrl?: string | null;
  createdByAvatarUrl?: string | null;
}

export interface TaskListItem {
  id: string;
  teamId: string;
  teamName: string;
  title: string;
  status: TaskStatus;
  priority: TaskPriority;
  dueDate: string | null;
  isOverdue: boolean;
  createdById: string;
  createdByName: string;
  assignedToId: string | null;
  assignedToName: string | null;
  commentsCount: number;
  createdAt: string;
  updatedAt: string | null;
  position?: number;
  assignedToAvatarUrl?: string | null;
  createdByAvatarUrl?: string | null;
}

export type MediaProcessingStatus = 'Pending' | 'Processing' | 'Ready' | 'Failed';

export interface TaskAttachment {
  id: string;
  taskId: string;
  fileName: string;
  mimeType: string;
  isImage: boolean;
  uploadedSizeBytes: number;
  compressedSizeBytes: number | null;
  width: number | null;
  height: number | null;
  processingStatus: MediaProcessingStatus;
  failureReason: string | null;
  uploadedById: string;
  uploadedByName: string;
  createdAt: string;
}

export type TaskActivityAction =
  | 'TaskCreated'
  | 'StatusChanged'
  | 'AssigneeChanged'
  | 'PriorityChanged'
  | 'DueDateChanged'
  | 'TaskUpdated'
  | 'AttachmentUploaded'
  | 'AttachmentDeleted';

export interface TaskActivity {
  id: string;
  taskId: string;
  actorUserId: string | null;
  actorName: string;
  actorAvatarUrl: string | null;
  action: TaskActivityAction;
  fromValue: string | null;
  toValue: string | null;
  createdAt: string;
}

export interface Comment {
  id: string;
  content: string;
  taskId: string;
  userId: string;
  userName: string;
  createdAt: string;
  updatedAt: string | null;
}

export interface Notification {
  id: string;
  message: string;
  type: NotificationType;
  isRead: boolean;
  relatedTaskId: string | null;
  relatedTeamId: string | null;
  createdAt: string;
}

export interface Dashboard {
  teams: TeamSummary[];
  myAssignedTasks: StatusCounts;
  myOpenCreatedTasks: number;
  overdueTasks: number;
  dueSoonTasks: number;
  unreadNotifications: number;
  recentTasks: TaskListItem[];
}

export interface RegisterRequest {
  firstName: string;
  lastName: string;
  email: string;
  password: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

export interface UpdateUserRequest {
  firstName: string;
  lastName: string;
  email: string;
}

export interface CreateTeamRequest {
  name: string;
  description: string;
}

export interface UpdateTeamRequest {
  name: string;
  description: string;
}

export interface AddTeamMemberRequest {
  email: string;
  role: TeamRole;
}

export interface CreateTaskRequest {
  title: string;
  description: string;
  priority: TaskPriority;
  dueDate: string | null;
  assignedToId: string | null;
}

export interface UpdateTaskRequest extends CreateTaskRequest {
  status: TaskStatus;
}

export interface MoveTaskRequest {
  status: TaskStatus;
  beforeTaskId: string | null;
}
