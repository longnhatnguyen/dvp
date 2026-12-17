import { Routes } from '@angular/router';
import { adminGuard, authGuard, guestGuard, mustChangeGuard, redirectHome, syncGuard, tabGuard } from './core/auth-guards';
import { Shell } from './layout/shell';

const tabPage = () => import('./features/tab-page').then(m => m.TabPage);
// Giữ chỗ tới khi gộp AdminUsersPage, AdminRolesPage, AdminAuditPage của NEYMAR-C.
const adminPage = () => import('./layout/admin-placeholder').then(m => m.AdminPlaceholder);

/** Contract mục 10. */
export const routes: Routes = [
  {
    path: 'dang-nhap',
    title: 'Đăng nhập · Cảng Đình Vũ',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login-page').then(m => m.LoginPage),
  },
  {
    path: 'doi-mat-khau',
    title: 'Đổi mật khẩu · Cảng Đình Vũ',
    canActivate: [authGuard],
    loadComponent: () => import('./features/auth/change-password-page').then(m => m.ChangePasswordPage),
  },
  {
    path: '',
    component: Shell,
    canActivate: [authGuard, mustChangeGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: redirectHome },
      {
        path: 'tong-quan',
        title: 'Tổng quan · Cảng Đình Vũ',
        canActivate: [tabGuard('overview')],
        loadComponent: () => import('./features/overview-page').then(m => m.OverviewPage),
      },
      { path: 'san-luong', title: 'Sản lượng · Cảng Đình Vũ', data: { tab: 'throughput' }, canActivate: [tabGuard('throughput')], loadComponent: tabPage },
      { path: 'khai-thac', title: 'Hiệu suất khai thác · Cảng Đình Vũ', data: { tab: 'operations' }, canActivate: [tabGuard('operations')], loadComponent: tabPage },
      { path: 'nhan-su', title: 'Nhân sự & Lương · Cảng Đình Vũ', data: { tab: 'workforce' }, canActivate: [tabGuard('workforce')], loadComponent: tabPage },
      { path: 'tai-chinh', title: 'Tài chính · Cảng Đình Vũ', data: { tab: 'finance' }, canActivate: [tabGuard('finance')], loadComponent: tabPage },
      { path: 'quan-tri/tai-khoan', title: 'Tài khoản · Quản trị', canActivate: [adminGuard('users')], loadComponent: () => import('./features/admin/users-page').then(m => m.AdminUsersPage) },
      { path: 'quan-tri/vai-tro', title: 'Vai trò · Quản trị', canActivate: [adminGuard('roles')], loadComponent: () => import('./features/admin/roles-page').then(m => m.AdminRolesPage) },
      { path: 'quan-tri/nhat-ky', title: 'Nhật ký · Quản trị', canActivate: [adminGuard('audit')], loadComponent: () => import('./features/admin/audit-page').then(m => m.AdminAuditPage) },
      { path: 'quan-tri/dong-bo', title: 'Đồng bộ dữ liệu · Quản trị', canActivate: [syncGuard], loadComponent: () => import('./features/sync/sync-runs-page').then(m => m.SyncRunsPage) },
      { path: 'quan-tri/ky-ghi-nhan', title: 'Kỳ ghi nhận chuyến tàu · Quản trị', canActivate: [syncGuard], loadComponent: () => import('./features/sync/vessels-page').then(m => m.VesselsPage) },
      {
        path: 'khong-co-quyen',
        title: 'Không có quyền · Cảng Đình Vũ',
        loadComponent: () => import('./features/forbidden/forbidden-page').then(m => m.ForbiddenPage),
      },
    ],
  },
  { path: '**', redirectTo: redirectHome },
];
