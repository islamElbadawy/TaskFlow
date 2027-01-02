const enPlural = new Intl.PluralRules('en-GB');
const enNum = new Intl.NumberFormat('en-GB');

function pickEn(n: number, forms: { one: string; other: string }): string {
  return enPlural.select(n) === 'one' ? forms.one : forms.other;
}

export const EN = {
  locale: 'en-GB',
  otherLang: 'العربية',
  skipToContent: 'Skip to content',
  theme: 'Theme',
  system: 'System',
  light: 'Light',
  dark: 'Dark',
  mainNav: 'Main navigation',
  today: 'Dashboard',
  tasks: 'Tasks',
  board: 'Board',
  members: 'Members',
  teams: 'Teams',
  myTeams: 'My teams',
  switchTeam: 'Switch team',
  createTeam: 'Create team',
  newTeamTitle: 'Create a new team',
  teamName: 'Team name',
  teamDescription: 'Description',
  teamNameRequired: 'Team name is required.',
  teamCreated: 'Team created',
  teamUpdated: 'Team updated',
  teamDeleted: 'Team deleted',
  teamSettings: 'Team settings',
  deleteTeam: 'Delete team',
  deleteTeamTitle: (name: string) => `Delete “${name}”?`,
  deleteTeamBody: 'All tasks, comments, and memberships inside this team will be permanently deleted.',
  allTeamsFilter: 'All',
  managedTeamsFilter: 'I manage',
  memberTeamsFilter: 'Member',
  noTeamsYet: 'You’re not in any team yet. Create your first team to start collaborating.',
  noTeamsMatchFilter: 'No teams match this filter.',
  memberCount: (n: number) =>
    pickEn(n, {
      one: `${enNum.format(n)} member`,
      other: `${enNum.format(n)} members`,
    }),
  addMember: 'Add member',
  addMemberHint: 'Enter the email of an existing Taskaty user.',
  memberAdded: 'Member added',
  memberRemoved: 'Member removed',
  leftTeam: 'You left the team',
  leaveTeam: 'Leave team',
  leaveTeamTitle: (name: string) => `Leave “${name}”?`,
  leaveTeamBody: 'Your open tasks in this team will be unassigned. You can only rejoin if an Admin adds you back.',
  removeMember: 'Remove',
  removeMemberTitle: (name: string) => `Remove ${name}?`,
  removeMemberBody: 'Their open tasks in this team will be unassigned.',
  lastTeamAdminRule: 'The last active Admin in a team can’t be demoted, removed, or leave.',
  teamAccessDenied: 'You don’t have access to this team.',
  teamNotFound: 'This team doesn’t exist.',
  backToDashboard: 'Back to dashboard',
  cannotCreateTaskMember: 'Only team Managers and Admins can create tasks in this team.',
  memberEmailPlaceholder: 'colleague@company.com',
  notifications: 'Notifications',
  markAllRead: 'Mark all as read',
  seeAllNotifications: 'See all notifications',
  unreadBadge: (n: number) => `Notifications, ${enNum.format(n)} unread`,
  roleMember: 'Member',
  roleManager: 'Manager',
  roleAdmin: 'Admin',
  profile: 'Profile',
  logOut: 'Log out',
  you: 'You',

  // Status & Priority
  statusTodo: 'To do',
  statusInProgress: 'In progress',
  statusDone: 'Done',
  priorityLow: 'Low',
  priorityMedium: 'Medium',
  priorityHigh: 'High',

  // Dashboard
  dashboardHeadline: (myInProgress: number, teamOverdue: number) => {
    const mine =
      myInProgress > 0
        ? pickEn(myInProgress, {
            one: `You have ${enNum.format(myInProgress)} task in progress.`,
            other: `You have ${enNum.format(myInProgress)} tasks in progress.`,
          })
        : 'Nothing in progress for you right now.';
    const late =
      teamOverdue > 0
        ? `The team has ${enNum.format(teamOverdue)} overdue.`
        : 'Nothing is overdue.';
    return `${mine} ${late}`;
  },
  teamTasks: (n: number) => `The team’s ${enNum.format(n)} tasks`,
  openBoard: 'Open the board',
  stripLabel: (todo: number, inProgress: number, done: number) =>
    `${enNum.format(todo)} to do, ${enNum.format(inProgress)} in progress, ${enNum.format(done)} done`,
  dueThisWeek: 'Due this week',
  overdueCount: (n: number) => `${enNum.format(n)} overdue`,
  yourWork: 'Your work',
  openCreated: 'Open tasks you created',
  unreadNotifications: 'Unread notifications',
  recentTasks: 'Your recent tasks',
  nothingDue: 'Nothing due in the next 7 days.',
  noRecentTasks: 'No recent activity yet.',

  // Board & Task List
  allTasks: 'All tasks',
  newTask: 'New task',
  boardHint: 'Drag a task to another column to change its status, or up and down to reorder it.',
  boardHintStatusOnly: 'Drag a task to another column to change its status.',
  reordered: (title: string, status: string) => `Reordered “${title}” in ${status}`,
  moved: (title: string, status: string) => `Moved “${title}” to ${status}`,
  undo: 'Undo',
  lockedTooltip: 'Only the creator, assignee, a Manager or an Admin can move this task',
  lockedShort: 'Locked',
  moveTaskAria: (title: string) => `Move “${title}” to another column`,
  moveToColumn: (status: string) => `Move to ${status}`,
  open: 'Open',
  noDueDate: 'No due date',
  loadMore: 'Load more',
  overdueToday: 'Overdue today',
  daysOverdue: (n: number) =>
    pickEn(n, {
      one: `${enNum.format(n)} day overdue`,
      other: `${enNum.format(n)} days overdue`,
    }),
  any: 'Any',
  anyone: 'Anyone',
  unassigned: 'Unassigned',
  overdueOnly: 'Overdue only',
  searchTasks: 'Search tasks',
  clearFilters: 'Clear filters',
  colTask: 'Task',
  showingRange: (from: number, to: number, total: number) =>
    `Showing ${enNum.format(from)} to ${enNum.format(to)} of ${enNum.format(total)}`,
  previous: 'Previous',
  next: 'Next',
  rows: 'Rows',
  emptyFiltered: 'No tasks match these filters.',
  emptyTasks: 'No tasks yet. Create the first one.',

  // Task page
  edit: 'Edit',
  delete: 'Delete',
  commentsCount: (n: number) =>
    n > 0
      ? pickEn(n, {
          one: `${enNum.format(n)} comment`,
          other: `${enNum.format(n)} comments`,
        })
      : 'No comments yet',
  commentsCol: 'Comments',
  loadOlderComments: 'Load older comments',
  addComment: 'Add a comment',
  postComment: 'Post comment',
  commentPosted: 'Comment posted',
  edited: 'edited',
  cancel: 'Cancel',
  status: 'Status',
  assignedTo: 'Assigned to',
  due: 'Due',
  priority: 'Priority',
  createdBy: 'Created by',
  createdVal: (who: string, ago: string) => `${who}, ${ago}`,
  noDescription: 'No description',
  statusChanged: (status: string) => `Status changed to ${status}`,
  assigneeChanged: 'Assignee updated',
  taskNotFound: 'This task was deleted or never existed.',
  backToTasks: 'Back to tasks',
  deleteTaskTitle: (title: string) => `Delete “${title}”?`,
  deleteTaskBody: (comments: number) =>
    comments > 0
      ? pickEn(comments, {
          one: `Its ${enNum.format(comments)} comment is deleted too.`,
          other: `Its ${enNum.format(comments)} comments are deleted too.`,
        })
      : 'This can’t be undone.',
  taskDeleted: 'Task deleted',
  deleteCommentTitle: 'Delete this comment?',
  deleteCommentBody: 'This can’t be undone.',
  commentDeleted: 'Comment deleted',

  // Task Form
  newTaskTitle: 'New task',
  editTaskTitle: 'Edit task',
  title: 'Title',
  description: 'Description',
  optional: '(optional)',
  dueDate: 'Due date',
  clear: 'Clear',
  assignee: 'Assignee',
  createTask: 'Create task',
  saveChanges: 'Save changes',
  titleRequired: 'Title is required.',
  titleTooLong: 'Title must be 200 characters or fewer.',
  descriptionTooLong: 'Description must be 2000 characters or fewer.',
  taskCreated: 'Task created',
  changesSaved: 'Changes saved',
  newStartsTodo: 'New tasks start in To do.',
  discardTitle: 'Discard changes?',
  discardBody: 'Your edits to this task will be lost.',
  discard: 'Discard',
  keepEditing: 'Keep editing',

  // Auth
  tagline: 'Your team’s work, moving.',
  taglineSub: 'Assign tasks, move them to done and see what’s due, together.',
  logIn: 'Log in',
  welcomeSub: 'Welcome back to your team’s board.',
  email: 'Email',
  password: 'Password',
  newHere: 'New here?',
  createAccount: 'Create an account',
  showPassword: 'Show password',
  hidePassword: 'Hide password',
  sessionEnded: 'Your session ended. Please log in again.',
  badCredentials: 'Email or password is incorrect.',
  tooManyAttempts: (n: number) => `Too many attempts. Try again in ${enNum.format(n)} seconds.`,
  createAccountTitle: 'Create your account',
  registerSub: 'Join your team’s board in a minute.',
  firstName: 'First name',
  lastName: 'Last name',
  confirmPassword: 'Confirm password',
  passwordHint: 'At least 6 characters.',
  createAccountBtn: 'Create account',
  haveAccount: 'Already have an account?',
  fieldRequired: 'This field is required.',
  passwordShort: 'Use at least 6 characters.',
  passwordMismatch: 'Passwords don’t match.',
  emailInvalid: 'Enter a valid email address.',
  emailTaken: 'This email is already registered.',
  welcomeToast: 'Welcome to Taskaty',
  orContinueWith: 'or continue with',
  continueWithGoogle: 'Continue with Google',
  signUpWithGoogle: 'Sign up with Google',
  googleSignInFailed: 'Google sign-in failed. Please try again.',
  googleAccountPasswordNote:
    'You signed in with Google. Password login is not enabled for this account.',
  superAdminNav: 'Admin',
  superAdminTitle: 'Super Admin Control Plane',
  superAdminPrivacyNote:
    'Manage teams, creators, members, user accounts, and system audit logs. Team task titles, descriptions, and comments remain private.',
  adminTeamsTab: 'Teams',
  adminUsersTab: 'Users',
  adminAuditTab: 'Audit log',
  adminAnnouncementsTab: 'Announcements',
  searchTeams: 'Search team or creator',
  unknownUser: 'Unknown',
  viewDetails: 'Details',
  teamDetailsTitle: 'Team details',
  teamMembersList: 'Team members',
  noMembersYet: 'No members in this team.',
  suspendedBy: 'Suspended by',
  searchUsers: 'Search name or email',
  noUsersMatchFilter: 'No users match this filter.',
  authMethod: 'Sign-in',
  authPassword: 'Password',
  authGoogle: 'Google',
  authBoth: 'Password + Google',
  superAdminBadge: 'Super Admin',
  youBadge: 'You',
  deactivateUser: 'Deactivate',
  reactivateUser: 'Reactivate',
  deleteUser: 'Delete',
  deactivateUserTitle: (name: string) => `Deactivate “${name}”?`,
  deactivateUserBody:
    'Their active sessions will be revoked immediately and they won’t be able to log in until reactivated.',
  reactivateUserTitle: (name: string) => `Reactivate “${name}”?`,
  deleteUserTitle: (name: string) => `Permanently delete “${name}”?`,
  deleteUserBody:
    'This cannot be undone. Users who created tasks, wrote comments, or are the last active Admin of a team cannot be deleted—deactivate them instead.',
  userDeactivatedToast: 'User deactivated',
  userReactivatedToast: 'User reactivated',
  userDeletedToast: 'User deleted',
  teamsCountLabel: 'Teams',
  createdTeamsLabel: 'Created',
  searchAuditLogs: 'Search actor, target, or details',
  allActions: 'All actions',
  allTargets: 'All targets',
  refresh: 'Refresh',
  colTimestamp: 'Time',
  colAction: 'Action',
  colActor: 'Actor',
  colTarget: 'Target',
  colDetails: 'Details',
  noAuditLogsYet: 'No audit log entries yet.',
  auditActionLabel: (action: string): string => {
    const labels: Record<string, string> = {
      TeamCreated: 'Team created',
      TeamDeleted: 'Team deleted',
      TeamSuspended: 'Team suspended',
      TeamReactivated: 'Team reactivated',
      TeamMemberAdded: 'Member added',
      TeamMemberRemoved: 'Member removed',
      TeamRoleChanged: 'Role changed',
      UserRegistered: 'User registered',
      UserDeactivated: 'User deactivated',
      UserReactivated: 'User reactivated',
      UserDeleted: 'User deleted',
      UserDeletedSelf: 'Account self-deleted',
      AnnouncementBroadcast: 'Announcement sent',
    };
    return labels[action] ?? action;
  },
  auditTargetLabel: (target: string): string => {
    const labels: Record<string, string> = {
      Team: 'Team',
      User: 'User',
      Announcement: 'Announcement',
    };
    return labels[target] ?? target;
  },
  suspended: 'Suspended',
  suspendTeam: 'Suspend team',
  reactivateTeam: 'Reactivate team',
  suspendTeamTitle: (name: string) => `Suspend “${name}”?`,
  suspendTeamBody: 'Members will be locked out of all team content until reactivated.',
  reactivateTeamTitle: (name: string) => `Reactivate “${name}”?`,
  suspensionReasonLabel: 'Reason (shown to team members)',
  teamSuspendedToast: 'Team suspended',
  teamReactivatedToast: 'Team reactivated',
  teamSuspendedDefault: 'This team has been suspended by an administrator.',
  teamLockedLabel: 'Access locked',
  sendAnnouncement: 'Send announcement',
  announcementMessage: 'Message',
  targetAudience: 'Audience',
  audienceAllUsers: 'All active users',
  audienceTeamAdmins: 'Team admins only',
  alsoSendEmail: 'Also send by email',
  announcementHistory: 'Broadcast history',
  noAnnouncementsYet: 'No announcements sent yet.',
  recipientsCount: (n: number) =>
    pickEn(n, {
      one: `${enNum.format(n)} recipient`,
      other: `${enNum.format(n)} recipients`,
    }),
  announcementSent: (n: number) => `Announcement sent to ${enNum.format(n)} users`,

  // Notifications
  filterAll: 'All',
  filterUnread: 'Unread',
  filterRead: 'Read',
  caughtUp: 'You’re all caught up.',
  markedReadCount: (n: number) => `Marked ${enNum.format(n)} as read`,
  allRead: 'All notifications marked as read',
  notifAssigned: (actor: string, task: string) => `${actor} assigned you “${task}”`,
  notifUpdated: (actor: string, task: string) => `${actor} updated “${task}”`,
  notifCompleted: (actor: string, task: string) => `${actor} completed “${task}”`,
  notifComment: (actor: string, task: string) => `${actor} commented on “${task}”`,
  notifDeadline: (task: string) => `“${task}” deadline is approaching`,
  notifTeamMemberAdded: (actor: string, team: string) => `${actor} added you to “${team}”`,
  notifTeamRoleChanged: (actor: string, team: string) => `${actor} changed your role in “${team}”`,
  notifWelcome:
    'Welcome to Taskaty! Create or join a team from your Dashboard, organize tasks on the Kanban Board, attach files to tasks, and personalize your profile photo. Click here anytime to open the quick tour.',

  // Release notes template (Super Admin)
  loadReleaseTemplate: 'Use What’s New template',
  releaseTemplateTitle: 'What’s New in Taskaty',
  releaseTemplateMessage:
    'We’ve rolled out major upgrades to help your teams move faster:\n' +
    '- Multi-team workspaces with per-team roles (Admin, Manager, Member)\n' +
    '- Sign in faster with Google Sign-In\n' +
    '- Profile photos and task attachments (PNG, JPG, WebP, PDF) with automatic image compression\n' +
    '- Forgot & Reset password via secure email link\n' +
    '- Branded Taskaty emails, live notifications, and an interactive Welcome Tour\n' +
    'Open Taskaty to explore the new experience!',

  // Welcome Tour
  quickTour: 'Quick tour',
  tourSkip: 'Skip',
  tourBack: 'Back',
  tourNext: 'Next',
  tourStart: 'Start tour',
  tourFinish: 'Get started',
  tourStepOf: (current: number, total: number) => `${enNum.format(current)} of ${enNum.format(total)}`,
  tourWelcomeTitle: 'Welcome to Taskaty!',
  tourWelcomeBody:
    'Let’s take a quick 30-second tour to see how teams, boards, notifications, and your profile work together.',
  tourCreateTeamTitle: 'Create your first team',
  tourCreateTeamBody:
    'Start a workspace for any project or group. Every team has its own board, tasks, and member roles (Admin, Manager, Member).',
  tourTeamSwitcherTitle: 'Switch between teams anytime',
  tourTeamSwitcherBody:
    'Jump quickly between all teams you belong to or start a new one right from the top bar.',
  tourYourWorkTitle: 'Track everything assigned to you',
  tourYourWorkBody:
    'See your Todo, In Progress, Done, overdue, and upcoming tasks across all your teams at a glance.',
  tourNotificationsTitle: 'Stay in sync with live notifications',
  tourNotificationsBody:
    'Get instant updates for assigned tasks, comments, deadlines, team invites, and system announcements.',
  tourAccountTitle: 'Personalize your profile & replay the tour',
  tourAccountBody:
    'Upload a profile photo, manage your password and theme, or replay this Quick tour anytime from here.',

  // Profile
  yourDetails: 'Your details',
  profileSaved: 'Profile saved',
  passwordSection: 'Password',
  currentPassword: 'Current password',
  newPassword: 'New password',
  changePasswordBtn: 'Change password',
  passwordChanged: 'Password changed. Please log in again.',
  wrongCurrentPassword: 'The current password is incorrect.',
  preferences: 'Preferences',
  themeAndLang: 'Theme and language',
  dangerZone: 'Danger zone',
  deleteAccount: 'Delete my account',
  deleteAccountBody:
    'Deleting your account can’t be undone. You can’t delete your account while you’re the last active Admin of a team or have created tasks.',
  deleteAccountTitle: 'Delete your account?',
  typeEmailConfirm: (email: string) => `Type ${email} to confirm.`,
  deleteForever: 'Delete account',
  cantDeleteOwnAccount:
    'Your account can’t be deleted while you’re the last active Admin of a team or have created tasks.',

  roleChanged: 'Role changed',
  colName: 'Name',
  colRole: 'Role',
  colJoined: 'Joined',
  active: 'Active',
  deactivated: 'Deactivated',
  roleChangeTitle: (name: string, role: string) => `Change ${name} to ${role}?`,
  roleChangeBody: 'The new role takes effect immediately.',
  changeRole: 'Change role',
  save: 'Save',

  // Profile Photo & Task Attachments
  profilePhoto: 'Profile photo',
  profilePhotoHint: 'PNG, JPG or WebP up to 5 MB. Automatically compressed to WebP.',
  uploadPhoto: 'Upload photo',
  changePhoto: 'Change photo',
  removePhoto: 'Remove photo',
  photoUpdated: 'Profile photo updated.',
  photoRemoved: 'Profile photo removed.',
  invalidPhotoType: 'Please choose a PNG, JPG or WebP image.',
  photoTooLarge: 'Image must be 5 MB or smaller.',
  attachments: 'Attachments',
  attachmentsCount: (n: number) => `${n} ${n === 1 ? 'attachment' : 'attachments'}`,
  uploadAttachment: 'Upload file',
  attachmentHint: 'PNG, JPG, WebP (up to 5 MB) or PDF (up to 10 MB). Images are compressed automatically.',
  noAttachments: 'No attachments yet.',
  attachmentUploaded: 'File uploaded.',
  attachmentDeleted: 'Attachment deleted.',
  deleteAttachmentTitle: 'Delete attachment?',
  deleteAttachmentBody: (name: string) => `Remove “${name}” from this task?`,
  attachmentOptimizing: 'Optimizing…',
  attachmentFailed: 'Processing failed',
  attachmentTooLarge: 'File exceeds the maximum allowed size.',
  attachmentInvalidType: 'Only PNG, JPG, WebP images and PDF documents are allowed.',
  download: 'Download',
  close: 'Close',
  preview: 'Preview',
  uploadedBy: (name: string) => `Uploaded by ${name}`,

  // Task History
  historyCount: (n: number) =>
    pickEn(n, {
      one: `${enNum.format(n)} activity`,
      other: `${enNum.format(n)} activities`,
    }),
  noHistoryYet: 'No activity recorded yet.',
  loadOlderHistory: 'Load older activity',
  historyCreated: 'created this task',
  historyMovedStatus: 'changed status',
  historyAssignedTo: (name: string) => `assigned to ${name}`,
  historyReassigned: (from: string, to: string) => `reassigned from ${from} to ${to}`,
  historyUnassigned: (from: string) => `unassigned ${from}`,
  historyPriorityChanged: (from: string, to: string) => `changed priority from ${from} to ${to}`,
  historyDueDateSet: (date: string) => `set due date to ${date}`,
  historyDueDateCleared: 'cleared the due date',
  historyDueDateChanged: (from: string, to: string) => `changed due date from ${from} to ${to}`,
  historyUpdatedDetails: 'updated task details',
  historyUploadedAttachment: 'uploaded attachment',
  historyDeletedAttachment: 'deleted attachment',

  // Forgot / Reset Password
  forgotPassword: 'Forgot password?',
  forgotPasswordTitle: 'Forgot password',
  forgotPasswordSub: 'Enter your email and we’ll send you a link to reset your password.',
  sendResetLink: 'Send reset link',
  resetLinkSentTitle: 'Check your email',
  resetLinkSentBody: 'If an account exists for that email, we’ve sent a password reset link. It expires in 30 minutes.',
  backToLogin: 'Back to log in',
  resetPasswordTitle: 'Reset password',
  resetPasswordSub: 'Choose a new password for your Taskaty account.',
  resetPasswordBtn: 'Reset password',
  passwordResetSuccess: 'Your password has been reset. Please log in with your new password.',
  invalidResetLinkTitle: 'Invalid or expired link',
  invalidResetLinkBody: 'This password reset link is missing, invalid, or has expired. Request a new one below.',
  requestNewResetLink: 'Request a new link',

  // Common / Errors / Not found
  notFoundTitle: 'This page doesn’t exist.',
  notFoundSub: 'The link may be old, or the page was moved.',
  goToday: 'Go to Today',
  errorTitle: 'Couldn’t load this.',
  errorBody: 'Check your connection and try again.',
  retry: 'Retry',
  genericError: 'Something went wrong. Please try again.',
  offlineToast: 'You’re offline. Changes will fail until you reconnect.',
  forbiddenError: 'You don’t have permission to do that.',
  loading: 'Loading…',
} as const;

export type Dictionary = {
  readonly [K in keyof typeof EN]: (typeof EN)[K] extends (...args: infer A) => string
    ? (...args: A) => string
    : string;
};

export type TranslationKey = keyof Dictionary;
