import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { guestGuard } from './core/auth/guest.guard';
import { superAdminGuard } from './core/auth/super-admin.guard';
import { unsavedChangesGuard } from './core/auth/unsaved-changes.guard';

export const routes: Routes = [
  {
    path: 'login',
    title: 'logIn',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login.page').then((m) => m.LoginPage),
  },
  {
    path: 'register',
    title: 'createAccountTitle',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/register.page').then((m) => m.RegisterPage),
  },
  {
    path: 'forgot-password',
    title: 'forgotPasswordTitle',
    canActivate: [guestGuard],
    loadComponent: () =>
      import('./features/auth/forgot-password.page').then((m) => m.ForgotPasswordPage),
  },
  {
    path: 'reset-password',
    title: 'resetPasswordTitle',
    loadComponent: () =>
      import('./features/auth/reset-password.page').then((m) => m.ResetPasswordPage),
  },
  {
    path: '',
    loadComponent: () => import('./layout/shell').then((m) => m.AppShell),
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        title: 'today',
        loadComponent: () =>
          import('./features/dashboard/dashboard.page').then((m) => m.DashboardPage),
      },
      {
        path: 'teams/:teamId',
        loadComponent: () => import('./features/teams/team-layout').then((m) => m.TeamLayout),
        children: [
          { path: '', pathMatch: 'full', redirectTo: 'board' },
          {
            path: 'board',
            title: 'board',
            loadComponent: () => import('./features/tasks/board.page').then((m) => m.BoardPage),
          },
          {
            path: 'tasks',
            title: 'allTasks',
            loadComponent: () =>
              import('./features/tasks/task-list.page').then((m) => m.TaskListPage),
          },
          {
            path: 'tasks/new',
            title: 'newTaskTitle',
            canDeactivate: [unsavedChangesGuard],
            loadComponent: () =>
              import('./features/tasks/task-form.page').then((m) => m.TaskFormPage),
          },
          {
            path: 'tasks/:id/edit',
            title: 'editTaskTitle',
            canDeactivate: [unsavedChangesGuard],
            loadComponent: () =>
              import('./features/tasks/task-form.page').then((m) => m.TaskFormPage),
          },
          {
            path: 'tasks/:id',
            title: 'tasks',
            loadComponent: () => import('./features/tasks/task.page').then((m) => m.TaskPage),
          },
          {
            path: 'members',
            title: 'members',
            loadComponent: () =>
              import('./features/teams/team-members.page').then((m) => m.TeamMembersPage),
          },
        ],
      },
      {
        path: 'tasks/:id',
        title: 'tasks',
        loadComponent: () =>
          import('./features/tasks/task-redirect.page').then((m) => m.TaskRedirectPage),
      },
      {
        path: 'notifications',
        title: 'notifications',
        loadComponent: () =>
          import('./features/notifications/notifications.page').then((m) => m.NotificationsPage),
      },
      {
        path: 'profile',
        title: 'profile',
        loadComponent: () => import('./features/profile/profile.page').then((m) => m.ProfilePage),
      },
      {
        path: 'admin',
        title: 'superAdminTitle',
        canActivate: [superAdminGuard],
        loadComponent: () =>
          import('./features/super-admin/super-admin.page').then((m) => m.SuperAdminPage),
      },
    ],
  },
  {
    path: '**',
    title: 'notFoundTitle',
    loadComponent: () => import('./features/not-found/not-found.page').then((m) => m.NotFoundPage),
  },
];
