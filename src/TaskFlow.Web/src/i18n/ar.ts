import type { Dictionary } from './en';

const arPlural = new Intl.PluralRules('ar-EG');
const arNum = new Intl.NumberFormat('ar-EG');

interface ArabicPluralForms {
  zero?: string;
  one?: string;
  two?: string;
  few?: string;
  many?: string;
  other: string;
}

export function pickAr(n: number, forms: ArabicPluralForms): string {
  const category = arPlural.select(n);
  return forms[category] ?? forms.other;
}

export const AR = {
  locale: 'ar-EG',
  otherLang: 'English',
  skipToContent: 'تخطَّ إلى المحتوى',
  theme: 'المظهر',
  system: 'حسب النظام',
  light: 'فاتح',
  dark: 'داكن',
  mainNav: 'القائمة الرئيسية',
  today: 'لوحة التحكم',
  tasks: 'المهام',
  board: 'اللوحة',
  members: 'الأعضاء',
  teams: 'الفرق',
  myTeams: 'فرقي',
  switchTeam: 'تبديل الفريق',
  createTeam: 'إنشاء فريق',
  newTeamTitle: 'إنشاء فريق جديد',
  teamName: 'اسم الفريق',
  teamDescription: 'الوصف',
  teamNameRequired: 'اسم الفريق مطلوب.',
  teamCreated: 'تم إنشاء الفريق',
  teamUpdated: 'تم تحديث الفريق',
  teamDeleted: 'تم حذف الفريق',
  teamSettings: 'إعدادات الفريق',
  deleteTeam: 'حذف الفريق',
  deleteTeamTitle: (name: string) => `حذف «${name}»؟`,
  deleteTeamBody: 'سيتم حذف كل المهام والتعليقات والعضويات في هذا الفريق نهائيًا.',
  allTeamsFilter: 'الكل',
  managedTeamsFilter: 'أديرها',
  memberTeamsFilter: 'عضو',
  noTeamsYet: 'لست عضوًا في أي فريق بعد. أنشئ أول فريق للبدء.',
  noTeamsMatchFilter: 'لا توجد فرق تطابق هذا التصفية.',
  memberCount: (n: number) =>
    pickAr(n, {
      one: 'عضو واحد',
      two: 'عضوان',
      few: `${arNum.format(n)} أعضاء`,
      many: `${arNum.format(n)} عضوًا`,
      other: `${arNum.format(n)} عضو`,
    }),
  addMember: 'إضافة عضو',
  addMemberHint: 'أدخل البريد الإلكتروني لمستخدم مسجّل في Taskaty.',
  memberAdded: 'تمت إضافة العضو',
  memberRemoved: 'تمت إزالة العضو',
  leftTeam: 'لقد غادرت الفريق',
  leaveTeam: 'مغادرة الفريق',
  leaveTeamTitle: (name: string) => `مغادرة «${name}»؟`,
  leaveTeamBody: 'سيتم إلغاء إسناد مهامك المفتوحة في هذا الفريق. لن تعود إلا إذا أعادك مسؤول.',
  removeMember: 'إزالة',
  removeMemberTitle: (name: string) => `إزالة ${name}؟`,
  removeMemberBody: 'سيتم إلغاء إسناد مهامه المفتوحة في هذا الفريق.',
  lastTeamAdminRule: 'لا يمكن خفض دور آخر مسؤول نشط في الفريق أو إزالته أو مغادرته.',
  teamAccessDenied: 'ليس لديك صلاحية للوصول إلى هذا الفريق.',
  teamNotFound: 'هذا الفريق غير موجود.',
  backToDashboard: 'العودة إلى لوحة التحكم',
  cannotCreateTaskMember: 'مديرو ومسؤولو الفريق فقط يمكنهم إنشاء مهام في هذا الفريق.',
  memberEmailPlaceholder: 'colleague@company.com',
  notifications: 'الإشعارات',
  markAllRead: 'تعليم الكل كمقروء',
  seeAllNotifications: 'عرض كل الإشعارات',
  unreadBadge: (n: number) => `الإشعارات، ${arNum.format(n)} غير مقروءة`,
  roleMember: 'عضو',
  roleManager: 'مدير',
  roleAdmin: 'مسؤول',
  profile: 'الملف الشخصي',
  logOut: 'تسجيل الخروج',
  you: 'أنت',

  // Status & Priority
  statusTodo: 'للتنفيذ',
  statusInProgress: 'قيد التنفيذ',
  statusDone: 'منجزة',
  priorityLow: 'منخفضة',
  priorityMedium: 'متوسطة',
  priorityHigh: 'عالية',

  // Dashboard
  dashboardHeadline: (myInProgress: number, teamOverdue: number) => {
    const mine =
      myInProgress > 0
        ? pickAr(myInProgress, {
            one: 'لديك مهمة واحدة قيد التنفيذ.',
            two: 'لديك مهمتان قيد التنفيذ.',
            few: `لديك ${arNum.format(myInProgress)} مهام قيد التنفيذ.`,
            many: `لديك ${arNum.format(myInProgress)} مهمة قيد التنفيذ.`,
            other: `لديك ${arNum.format(myInProgress)} مهمة قيد التنفيذ.`,
          })
        : 'لا شيء قيد التنفيذ لك الآن.';
    const late =
      teamOverdue > 0
        ? pickAr(teamOverdue, {
            one: 'لدى الفريق مهمة متأخرة.',
            two: 'لدى الفريق مهمتان متأخرتان.',
            few: `لدى الفريق ${arNum.format(teamOverdue)} مهام متأخرة.`,
            many: `لدى الفريق ${arNum.format(teamOverdue)} مهمة متأخرة.`,
            other: `لدى الفريق ${arNum.format(teamOverdue)} مهمة متأخرة.`,
          })
        : 'لا توجد مهام متأخرة.';
    return `${mine} ${late}`;
  },
  teamTasks: (n: number) => `مهام الفريق: ${arNum.format(n)}`,
  openBoard: 'افتح اللوحة',
  stripLabel: (todo: number, inProgress: number, done: number) =>
    `${arNum.format(todo)} للتنفيذ، ${arNum.format(inProgress)} قيد التنفيذ، ${arNum.format(done)} منجزة`,
  dueThisWeek: 'المستحق هذا الأسبوع',
  overdueCount: (n: number) => `${arNum.format(n)} متأخرة`,
  yourWork: 'عملك',
  openCreated: 'مهام أنشأتها ولم تُنجز',
  unreadNotifications: 'إشعارات غير مقروءة',
  recentTasks: 'مهامك الأخيرة',
  nothingDue: 'لا شيء مستحق خلال الأيام السبعة القادمة.',
  noRecentTasks: 'لا يوجد نشاط حديث بعد.',

  // Board & Task List
  allTasks: 'كل المهام',
  newTask: 'مهمة جديدة',
  boardHint: 'اسحب مهمة إلى عمود آخر لتغيير حالتها، أو لأعلى ولأسفل لإعادة ترتيبها.',
  boardHintStatusOnly: 'اسحب مهمة إلى عمود آخر لتغيير حالتها.',
  reordered: (title: string, status: string) => `أُعيد ترتيب «${title}» في ${status}`,
  moved: (title: string, status: string) => `نُقلت «${title}» إلى ${status}`,
  undo: 'تراجع',
  lockedTooltip: 'لا ينقل هذه المهمة إلا منشئها أو المسند إليه أو مدير أو مسؤول',
  lockedShort: 'مقفلة',
  moveTaskAria: (title: string) => `نقل «${title}» إلى عمود آخر`,
  moveToColumn: (status: string) => `نقل إلى ${status}`,
  open: 'فتح',
  noDueDate: 'بلا موعد',
  loadMore: 'تحميل المزيد',
  overdueToday: 'متأخرة اليوم',
  daysOverdue: (n: number) =>
    pickAr(n, {
      one: 'متأخرة يومًا',
      two: 'متأخرة يومين',
      few: `متأخرة ${arNum.format(n)} أيام`,
      many: `متأخرة ${arNum.format(n)} يومًا`,
      other: `متأخرة ${arNum.format(n)} يوم`,
    }),
  any: 'الكل',
  anyone: 'أي شخص',
  unassigned: 'غير مسندة',
  overdueOnly: 'المتأخرة فقط',
  searchTasks: 'ابحث في المهام',
  clearFilters: 'مسح عوامل التصفية',
  colTask: 'المهمة',
  showingRange: (from: number, to: number, total: number) =>
    `عرض ${arNum.format(from)} إلى ${arNum.format(to)} من ${arNum.format(total)}`,
  previous: 'السابق',
  next: 'التالي',
  rows: 'الصفوف',
  emptyFiltered: 'لا توجد مهام تطابق عوامل التصفية.',
  emptyTasks: 'لا توجد مهام بعد. أنشئ أول مهمة.',

  // Task page
  edit: 'تعديل',
  delete: 'حذف',
  commentsCount: (n: number) =>
    n > 0
      ? pickAr(n, {
          one: 'تعليق واحد',
          two: 'تعليقان',
          few: `${arNum.format(n)} تعليقات`,
          many: `${arNum.format(n)} تعليقًا`,
          other: `${arNum.format(n)} تعليق`,
        })
      : 'لا تعليقات بعد',
  commentsCol: 'التعليقات',
  loadOlderComments: 'تحميل التعليقات الأقدم',
  addComment: 'أضف تعليقًا',
  postComment: 'نشر التعليق',
  commentPosted: 'تم نشر التعليق',
  edited: 'معدَّل',
  cancel: 'إلغاء',
  status: 'الحالة',
  assignedTo: 'مسندة إلى',
  due: 'الموعد',
  priority: 'الأولوية',
  createdBy: 'أنشأها',
  createdVal: (who: string, ago: string) => `${who}، ${ago}`,
  noDescription: 'بلا وصف',
  statusChanged: (status: string) => `تغيّرت الحالة إلى ${status}`,
  assigneeChanged: 'تم تحديث المسند إليه',
  taskNotFound: 'هذه المهمة حُذفت أو لم تكن موجودة.',
  backToTasks: 'العودة إلى المهام',
  deleteTaskTitle: (title: string) => `حذف «${title}»؟`,
  deleteTaskBody: (comments: number) =>
    comments > 0
      ? pickAr(comments, {
          one: 'سيُحذف تعليقها أيضًا.',
          two: 'سيُحذف تعليقاها أيضًا.',
          few: `ستُحذف تعليقاتها الـ${arNum.format(comments)} أيضًا.`,
          many: `ستُحذف تعليقاتها الـ${arNum.format(comments)} أيضًا.`,
          other: `ستُحذف تعليقاتها الـ${arNum.format(comments)} أيضًا.`,
        })
      : 'لا يمكن التراجع عن ذلك.',
  taskDeleted: 'تم حذف المهمة',
  deleteCommentTitle: 'حذف هذا التعليق؟',
  deleteCommentBody: 'لا يمكن التراجع عن ذلك.',
  commentDeleted: 'تم حذف التعليق',

  // Task Form
  newTaskTitle: 'مهمة جديدة',
  editTaskTitle: 'تعديل المهمة',
  title: 'العنوان',
  description: 'الوصف',
  optional: '(اختياري)',
  dueDate: 'تاريخ الاستحقاق',
  clear: 'مسح',
  assignee: 'المسند إليه',
  createTask: 'إنشاء المهمة',
  saveChanges: 'حفظ التغييرات',
  titleRequired: 'العنوان مطلوب.',
  titleTooLong: 'يجب ألا يتجاوز العنوان ٢٠٠ حرف.',
  descriptionTooLong: 'يجب ألا يتجاوز الوصف ٢٠٠٠ حرف.',
  taskCreated: 'تم إنشاء المهمة',
  changesSaved: 'تم حفظ التغييرات',
  newStartsTodo: 'تبدأ المهام الجديدة في «للتنفيذ».',
  discardTitle: 'تجاهل التغييرات؟',
  discardBody: 'ستفقد تعديلاتك على هذه المهمة.',
  discard: 'تجاهل',
  keepEditing: 'متابعة التعديل',

  // Auth
  tagline: 'عمل فريقك، في حركة.',
  taglineSub: 'أسنِد المهام، وانقلها إلى الإنجاز، وتابِع ما يقترب موعده، معًا.',
  logIn: 'تسجيل الدخول',
  welcomeSub: 'مرحبًا بعودتك إلى لوحة فريقك.',
  email: 'البريد الإلكتروني',
  password: 'كلمة المرور',
  newHere: 'جديد هنا؟',
  createAccount: 'أنشئ حسابًا',
  showPassword: 'إظهار كلمة المرور',
  hidePassword: 'إخفاء كلمة المرور',
  sessionEnded: 'انتهت جلستك. يُرجى تسجيل الدخول مرة أخرى.',
  badCredentials: 'البريد الإلكتروني أو كلمة المرور غير صحيحة.',
  tooManyAttempts: (n: number) => `محاولات كثيرة. حاول مرة أخرى بعد ${arNum.format(n)} ثانية.`,
  createAccountTitle: 'أنشئ حسابك',
  registerSub: 'انضم إلى لوحة فريقك في دقيقة.',
  firstName: 'الاسم الأول',
  lastName: 'اسم العائلة',
  confirmPassword: 'تأكيد كلمة المرور',
  passwordHint: '٦ أحرف على الأقل.',
  createAccountBtn: 'إنشاء الحساب',
  haveAccount: 'لديك حساب بالفعل؟',
  fieldRequired: 'هذا الحقل مطلوب.',
  passwordShort: 'استخدم ٦ أحرف على الأقل.',
  passwordMismatch: 'كلمتا المرور غير متطابقتين.',
  emailInvalid: 'أدخل بريدًا إلكترونيًا صحيحًا.',
  emailTaken: 'هذا البريد مسجّل بالفعل.',
  welcomeToast: 'مرحبًا بك في Taskaty',
  orContinueWith: 'أو تابع باستخدام',
  continueWithGoogle: 'المتابعة باستخدام Google',
  signUpWithGoogle: 'إنشاء حساب باستخدام Google',
  googleSignInFailed: 'فشل تسجيل الدخول بجوجل. يُرجى المحاولة مرة أخرى.',
  googleAccountPasswordNote:
    'أنت مسجّل الدخول بحساب جوجل. تسجيل الدخول بكلمة المرور غير مفعّل لهذا الحساب.',
  superAdminNav: 'الإدارة',
  superAdminTitle: 'لوحة تحكم السوبر أدمن',
  superAdminPrivacyNote:
    'إدارة الفرق ومنشئيها وأعضائها وحسابات المستخدمين وسجل تدقيق النظام. تظل عناوين المهام وتفاصيلها والتعليقات خاصة.',
  adminTeamsTab: 'الفرق',
  adminUsersTab: 'المستخدمون',
  adminAuditTab: 'سجل التدقيق',
  adminAnnouncementsTab: 'الإعلانات',
  searchTeams: 'ابحث باسم الفريق أو المنشئ',
  unknownUser: 'غير معروف',
  viewDetails: 'التفاصيل',
  teamDetailsTitle: 'تفاصيل الفريق',
  teamMembersList: 'أعضاء الفريق',
  noMembersYet: 'لا يوجد أعضاء في هذا الفريق.',
  suspendedBy: 'تم التعليق بواسطة',
  searchUsers: 'ابحث بالاسم أو البريد الإلكتروني',
  noUsersMatchFilter: 'لا يوجد مستخدمون يطابقون هذا البحث.',
  authMethod: 'طريقة الدخول',
  authPassword: 'كلمة مرور',
  authGoogle: 'Google',
  authBoth: 'كلمة مرور + Google',
  superAdminBadge: 'مشرف عام',
  youBadge: 'أنت',
  deactivateUser: 'تعطيل',
  reactivateUser: 'إعادة تفعيل',
  deleteUser: 'حذف',
  deactivateUserTitle: (name: string) => `تعطيل «${name}»؟`,
  deactivateUserBody:
    'سيتم إنهاء جلساته الحالية فوراً ولن يتمكن من تسجيل الدخول حتى تتم إعادة تفعيله.',
  reactivateUserTitle: (name: string) => `إعادة تفعيل «${name}»؟`,
  deleteUserTitle: (name: string) => `حذف «${name}» نهائياً؟`,
  deleteUserBody:
    'لا يمكن التراجع عن هذا الإجراء. لا يمكن حذف مستخدم أنشأ مهاماً أو تعليقات أو كان آخر مسؤول نشط في فريق — يمكنك تعطيله بدلاً من ذلك.',
  userDeactivatedToast: 'تم تعطيل المستخدم',
  userReactivatedToast: 'تمت إعادة تفعيل المستخدم',
  userDeletedToast: 'تم حذف المستخدم',
  teamsCountLabel: 'الفرق',
  createdTeamsLabel: 'أنشأها',
  searchAuditLogs: 'ابحث بالمنفّذ أو الهدف أو التفاصيل',
  allActions: 'كل الإجراءات',
  allTargets: 'كل الأهداف',
  refresh: 'تحديث',
  colTimestamp: 'الوقت',
  colAction: 'الإجراء',
  colActor: 'المنفّذ',
  colTarget: 'الهدف',
  colDetails: 'التفاصيل',
  noAuditLogsYet: 'لا توجد سجلات تدقيق بعد.',
  auditActionLabel: (action: string): string => {
    const labels: Record<string, string> = {
      TeamCreated: 'إنشاء فريق',
      TeamDeleted: 'حذف فريق',
      TeamSuspended: 'تعليق فريق',
      TeamReactivated: 'إعادة تفعيل فريق',
      TeamMemberAdded: 'إضافة عضو',
      TeamMemberRemoved: 'إزالة عضو',
      TeamRoleChanged: 'تغيير دور',
      UserRegistered: 'تسجيل مستخدم',
      UserDeactivated: 'تعطيل مستخدم',
      UserReactivated: 'إعادة تفعيل مستخدم',
      UserDeleted: 'حذف مستخدم',
      UserDeletedSelf: 'حذف ذاتي للحساب',
      AnnouncementBroadcast: 'إرسال إعلان',
    };
    return labels[action] ?? action;
  },
  auditTargetLabel: (target: string): string => {
    const labels: Record<string, string> = {
      Team: 'فريق',
      User: 'مستخدم',
      Announcement: 'إعلان',
    };
    return labels[target] ?? target;
  },
  suspended: 'موقوف',
  suspendTeam: 'إيقاف الفريق',
  reactivateTeam: 'إعادة التفعيل',
  suspendTeamTitle: (name: string) => `إيقاف فريق «${name}»؟`,
  suspendTeamBody: 'سيتم منع الأعضاء من الوصول لأي محتوى في الفريق حتى إعادة تفعيله.',
  reactivateTeamTitle: (name: string) => `إعادة تفعيل فريق «${name}»؟`,
  suspensionReasonLabel: 'السبب (يظهر لأعضاء الفريق)',
  teamSuspendedToast: 'تم إيقاف الفريق',
  teamReactivatedToast: 'تمت إعادة تفعيل الفريق',
  teamSuspendedDefault: 'تم إيقاف هذا الفريق من قِبل الإدارة.',
  teamLockedLabel: 'الوصول مقفول',
  sendAnnouncement: 'إرسال إشعار عام',
  announcementMessage: 'الرسالة',
  targetAudience: 'الفئة المستهدفة',
  audienceAllUsers: 'كل المستخدمين النشطين',
  audienceTeamAdmins: 'مسؤولو الفرق فقط',
  alsoSendEmail: 'إرسال عبر البريد الإلكتروني أيضاً',
  announcementHistory: 'سجل الإعلانات',
  noAnnouncementsYet: 'لم يتم إرسال أي إعلانات بعد.',
  recipientsCount: (n: number) =>
    pickAr(n, {
      one: 'مستلم واحد',
      two: 'مستلمان',
      few: `${arNum.format(n)} مستلمين`,
      many: `${arNum.format(n)} مستلماً`,
      other: `${arNum.format(n)} مستلم`,
    }),
  announcementSent: (n: number) => `تم إرسال الإشعار إلى ${arNum.format(n)} مستخدم`,

  // Notifications
  filterAll: 'الكل',
  filterUnread: 'غير المقروءة',
  filterRead: 'المقروءة',
  caughtUp: 'لا جديد، أنت على اطلاع بكل شيء.',
  markedReadCount: (n: number) => `تم تعليم ${arNum.format(n)} كمقروءة`,
  allRead: 'تم تعليم كل الإشعارات كمقروءة',
  notifAssigned: (actor: string, task: string) => `أسند إليك ${actor} «${task}»`,
  notifUpdated: (actor: string, task: string) => `حدّث ${actor} «${task}»`,
  notifCompleted: (actor: string, task: string) => `أنجز ${actor} «${task}»`,
  notifComment: (actor: string, task: string) => `علّق ${actor} على «${task}»`,
  notifDeadline: (task: string) => `يقترب موعد «${task}»`,
  notifTeamMemberAdded: (actor: string, team: string) => `أضافك ${actor} إلى فريق «${team}»`,
  notifTeamRoleChanged: (actor: string, team: string) => `غيّر ${actor} دورك في فريق «${team}»`,
  notifWelcome:
    'أهلاً بك في Taskaty! أنشئ فريقاً أو انضم لفريق من لوحة التحكم، نظّم المهام على لوحة Kanban، أضف مرفقات للمهام، وخصّص صورتك الشخصية. اضغط هنا في أي وقت لفتح الجولة التعريفية.',

  // Release notes template (Super Admin)
  loadReleaseTemplate: 'تعبئة قالب التحديثات',
  releaseTemplateTitle: 'تحديثات جديدة في Taskaty',
  releaseTemplateMessage:
    'أطلقنا مجموعة تحديثات مهمة لتسهيل شغل فرقك:\n' +
    '- مساحات عمل متعددة الفرق بصلاحيات مستقلة لكل فريق (مسؤول، مدير، عضو)\n' +
    '- تسجيل دخول أسرع باستخدام Google\n' +
    '- صور شخصية ومرفقات للمهام (PNG، JPG، WebP، PDF) مع ضغط تلقائي للصور\n' +
    '- استعادة وتغيير كلمة المرور عبر رابط آمن على البريد الإلكتروني\n' +
    '- رسائل بريد بهوية Taskaty وإشعارات فورية وجولة تعريفية تفاعلية\n' +
    'افتح Taskaty واستكشف الميزات الجديدة!',

  // Welcome Tour
  quickTour: 'جولة تعريفية',
  tourSkip: 'تخطي',
  tourBack: 'السابق',
  tourNext: 'التالي',
  tourStart: 'ابدأ الجولة',
  tourFinish: 'لنبدأ!',
  tourStepOf: (current: number, total: number) => `${arNum.format(current)} من ${arNum.format(total)}`,
  tourWelcomeTitle: 'أهلاً بك في Taskaty!',
  tourWelcomeBody:
    'خذ جولة سريعة لتتعرف على الفرق ولوحات المهام والإشعارات وإعدادات حسابك بسهولة.',
  tourCreateTeamTitle: 'أنشئ أول فريق لك',
  tourCreateTeamBody:
    'أنشئ مساحة عمل لكل مشروع أو مجموعة. كل فريق له لوحة مهام وأعضاء وصلاحيات خاصة به (مسؤول، مدير، عضو).',
  tourTeamSwitcherTitle: 'بدّل بين فرقك في أي وقت',
  tourTeamSwitcherBody:
    'تنقّل بسرعة بين كل الفرق التي تنتمي إليها أو أنشئ فريقاً جديداً مباشرة من الشريط العلوي.',
  tourYourWorkTitle: 'تابع كل مهامك في مكان واحد',
  tourYourWorkBody:
    'اعرف ملخص المهام المطلوبة والجارية والمنجزة والمتأخرة عبر جميع فرقك بنظرة واحدة.',
  tourNotificationsTitle: 'ابقَ على اطلاع بالإشعارات الفورية',
  tourNotificationsBody:
    'تصلك تحديثات لحظية عند إسناد المهام والتعليقات والمواعيد ودعوات الفرق وإعلانات النظام.',
  tourAccountTitle: 'خصّص حسابك وأعد الجولة متى شئت',
  tourAccountBody:
    'ارفع صورتك الشخصية وعدّل كلمة المرور والمظهر، أو أعد فتح الجولة التعريفية في أي وقت من هنا.',

  // Profile
  yourDetails: 'بياناتك',
  profileSaved: 'تم حفظ الملف الشخصي',
  passwordSection: 'كلمة المرور',
  currentPassword: 'كلمة المرور الحالية',
  newPassword: 'كلمة المرور الجديدة',
  changePasswordBtn: 'تغيير كلمة المرور',
  passwordChanged: 'تم تغيير كلمة المرور. يُرجى تسجيل الدخول مرة أخرى.',
  wrongCurrentPassword: 'كلمة المرور الحالية غير صحيحة.',
  preferences: 'التفضيلات',
  themeAndLang: 'المظهر واللغة',
  dangerZone: 'منطقة الخطر',
  deleteAccount: 'حذف حسابي',
  deleteAccountBody:
    'لا يمكن التراجع عن حذف حسابك. لا يمكنك حذف حسابك بينما أنت آخر مسؤول نشط في فريق أو أنشأت مهامًا.',
  deleteAccountTitle: 'حذف حسابك؟',
  typeEmailConfirm: (email: string) => `اكتب ${email} للتأكيد.`,
  deleteForever: 'حذف الحساب',
  cantDeleteOwnAccount:
    'لا يمكن حذف حسابك بينما أنت آخر مسؤول نشط في فريق أو أنشأت مهامًا.',

  roleChanged: 'تم تغيير الدور',
  colName: 'الاسم',
  colRole: 'الدور',
  colJoined: 'تاريخ الانضمام',
  active: 'نشط',
  deactivated: 'معطَّل',
  roleChangeTitle: (name: string, role: string) => `تغيير دور ${name} إلى ${role}؟`,
  roleChangeBody: 'يسري الدور الجديد فورًا.',
  changeRole: 'تغيير الدور',
  save: 'حفظ',

  // Profile Photo & Task Attachments
  profilePhoto: 'الصورة الشخصية',
  profilePhotoHint: 'PNG أو JPG أو WebP بحد أقصى 5 ميجابايت. تُضغط تلقائياً إلى WebP.',
  uploadPhoto: 'رفع صورة',
  changePhoto: 'تغيير الصورة',
  removePhoto: 'إزالة الصورة',
  photoUpdated: 'تم تحديث الصورة الشخصية.',
  photoRemoved: 'تمت إزالة الصورة الشخصية.',
  invalidPhotoType: 'يُرجى اختيار صورة PNG أو JPG أو WebP.',
  photoTooLarge: 'يجب ألا يزيد حجم الصورة عن 5 ميجابايت.',
  attachments: 'المرفقات',
  attachmentsCount: (n: number) =>
    n === 0 ? 'لا مرفقات' : n === 1 ? 'مرفق واحد' : n === 2 ? 'مرفقان' : `${n} مرفقات`,
  uploadAttachment: 'رفع ملف',
  attachmentHint: 'PNG أو JPG أو WebP (حتى 5 ميجابايت) أو PDF (حتى 10 ميجابايت). الصور تُضغط تلقائياً.',
  noAttachments: 'لا توجد مرفقات بعد.',
  attachmentUploaded: 'تم رفع الملف.',
  attachmentDeleted: 'تم حذف المرفق.',
  deleteAttachmentTitle: 'حذف المرفق؟',
  deleteAttachmentBody: (name: string) => `هل تريد إزالة «${name}» من هذه المهمة؟`,
  attachmentOptimizing: 'جارٍ الضغط…',
  attachmentFailed: 'فشلت المعالجة',
  attachmentTooLarge: 'حجم الملف يتجاوز الحد الأقصى المسموح.',
  attachmentInvalidType: 'مسموح فقط بصور PNG وJPG وWebP وملفات PDF.',
  download: 'تنزيل',
  close: 'إغلاق',
  preview: 'معاينة',
  uploadedBy: (name: string) => `رفعها ${name}`,

  // Task History
  historyCount: (n: number) =>
    pickAr(n, {
      one: 'نشاط واحد',
      two: 'نشاطان',
      few: `${arNum.format(n)} أنشطة`,
      many: `${arNum.format(n)} نشاطاً`,
      other: `${arNum.format(n)} نشاط`,
    }),
  noHistoryYet: 'لا يوجد سجل نشاط بعد.',
  loadOlderHistory: 'عرض أنشطة أقدم',
  historyCreated: 'أنشأ هذه المهمة',
  historyMovedStatus: 'غيّر الحالة',
  historyAssignedTo: (name: string) => `أسندها إلى ${name}`,
  historyReassigned: (from: string, to: string) => `أعاد إسنادها من ${from} إلى ${to}`,
  historyUnassigned: (from: string) => `ألغى إسنادها من ${from}`,
  historyPriorityChanged: (from: string, to: string) => `غيّر الأولوية من ${from} إلى ${to}`,
  historyDueDateSet: (date: string) => `حدد الموعد النهائي إلى ${date}`,
  historyDueDateCleared: 'أزال الموعد النهائي',
  historyDueDateChanged: (from: string, to: string) => `غيّر الموعد النهائي من ${from} إلى ${to}`,
  historyUpdatedDetails: 'حدّث تفاصيل المهمة',
  historyUploadedAttachment: 'رفع مرفقاً',
  historyDeletedAttachment: 'حذف مرفقاً',

  // Forgot / Reset Password
  forgotPassword: 'نسيت كلمة المرور؟',
  forgotPasswordTitle: 'نسيت كلمة المرور',
  forgotPasswordSub: 'أدخل بريدك الإلكتروني وسنرسل لك رابطاً لإعادة تعيين كلمة المرور.',
  sendResetLink: 'إرسال رابط إعادة التعيين',
  resetLinkSentTitle: 'تحقق من بريدك الإلكتروني',
  resetLinkSentBody: 'إذا كان هناك حساب مرتبط بهذا البريد الإلكتروني، فقد أرسلنا رابطاً لإعادة تعيين كلمة المرور. الرابط صالح لمدة 30 دقيقة.',
  backToLogin: 'العودة لتسجيل الدخول',
  resetPasswordTitle: 'إعادة تعيين كلمة المرور',
  resetPasswordSub: 'اختر كلمة مرور جديدة لحسابك في Taskaty.',
  resetPasswordBtn: 'تعيين كلمة المرور',
  passwordResetSuccess: 'تمت إعادة تعيين كلمة المرور بنجاح. سجّل الدخول بكلمة المرور الجديدة.',
  invalidResetLinkTitle: 'رابط غير صالح أو منتهي الصلاحية',
  invalidResetLinkBody: 'رابط إعادة تعيين كلمة المرور غير موجود أو غير صالح أو انتهت صلاحيته. اطلب رابطاً جديداً.',
  requestNewResetLink: 'طلب رابط جديد',

  // Common / Errors / Not found
  notFoundTitle: 'هذه الصفحة غير موجودة.',
  notFoundSub: 'ربما الرابط قديم، أو نُقلت الصفحة.',
  goToday: 'اذهب إلى اليوم',
  errorTitle: 'تعذّر التحميل.',
  errorBody: 'تحقق من اتصالك وحاول مرة أخرى.',
  retry: 'إعادة المحاولة',
  genericError: 'حدث خطأ ما. يُرجى المحاولة مرة أخرى.',
  offlineToast: 'أنت غير متصل. ستفشل التغييرات حتى يعود الاتصال.',
  forbiddenError: 'ليست لديك صلاحية للقيام بذلك.',
  loading: 'جارٍ التحميل…',
} as const satisfies Dictionary;
