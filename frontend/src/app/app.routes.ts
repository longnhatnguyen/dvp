import { Routes } from '@angular/router';
import { adminGuard, anyTabGuard, authGuard, guestGuard, mustChangeGuard, redirectContainer, redirectHome, syncGuard, tabGuard } from './core/auth-guards';
import { LIVE_TABS } from './core/tabs';
import { Shell } from './layout/shell';

const tabPage = () => import('./features/tab-page').then(m => m.TabPage);
const comingSoon = () => import('./features/coming-soon-page').then(m => m.ComingSoonPage);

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
      // Contract v1.15 mục 10, 17.3: báo cáo yêu thích, khi có ít nhất 1 tab số liệu.
      {
        path: 'yeu-thich',
        title: 'Yêu thích · Cảng Đình Vũ',
        canActivate: [anyTabGuard(LIVE_TABS)],
        loadComponent: () => import('./features/favorites-page').then(m => m.FavoritesPage),
      },
      // Module Container (Function List): 2 tab con, mỗi tab một endpoint như trước (throughput, operations).
      { path: 'container', pathMatch: 'full', redirectTo: redirectContainer },
      { path: 'container/san-luong', title: 'Sản lượng · Container · Cảng Đình Vũ', data: { tab: 'throughput' }, canActivate: [tabGuard('throughput')], loadComponent: tabPage },
      { path: 'container/khai-thac', title: 'Hiệu suất khai thác · Container · Cảng Đình Vũ', data: { tab: 'operations' }, canActivate: [tabGuard('operations')], loadComponent: tabPage },
      // Đường dẫn cũ: giữ cho link đã chia sẻ.
      { path: 'san-luong', redirectTo: 'container/san-luong' },
      { path: 'khai-thac', redirectTo: 'container/khai-thac' },
      // Module RoRo (contract v1.7): `GET /api/dashboard/roro`. Route `/roro` (contract ghi `/ro-ro`): giữ `/ro-ro` làm đường dẫn phụ.
      { path: 'roro', title: 'RoRo · Cảng Đình Vũ', data: { tab: 'roro' }, canActivate: [tabGuard('roro')], loadComponent: tabPage },
      { path: 'ro-ro', redirectTo: 'roro' },
      // Module chưa có dữ liệu: "Đang phát triển".
      // Hàng rời ẩn với mọi người cho tới khi có mã `bulk.*` (contract v1.15 mục 10): link cũ về trang đầu.
      { path: 'hang-roi', redirectTo: '/' },
      {
        path: 'tai-chinh', title: 'Tài chính · Cảng Đình Vũ', canActivate: [tabGuard('finance')], loadComponent: comingSoon,
        data: { heading: 'Tài chính' },
      },
      {
        path: 'nhan-su', title: 'Nhân sự · Cảng Đình Vũ', canActivate: [tabGuard('workforce')], loadComponent: comingSoon,
        data: { heading: 'Nhân sự' },
      },
      { path: 'quan-tri/tai-khoan', title: 'Tài khoản · Quản trị', canActivate: [adminGuard('users')], loadComponent: () => import('./features/admin/users-page').then(m => m.AdminUsersPage) },
      { path: 'quan-tri/nhom', title: 'Nhóm người dùng · Quản trị', canActivate: [adminGuard('groups')], loadComponent: () => import('./features/admin/groups-page').then(m => m.AdminGroupsPage) },
      { path: 'quan-tri/vai-tro', title: 'Vai trò · Quản trị', canActivate: [adminGuard('roles')], loadComponent: () => import('./features/admin/roles-page').then(m => m.AdminRolesPage) },
      { path: 'quan-tri/to-chuc', title: 'Phòng ban và chức vụ · Quản trị', canActivate: [adminGuard('org')], loadComponent: () => import('./features/admin/org-page').then(m => m.AdminOrgPage) },
      { path: 'quan-tri/lich-su-dang-nhap', title: 'Lịch sử đăng nhập · Quản trị', canActivate: [adminGuard('audit')], loadComponent: () => import('./features/admin/login-history-page').then(m => m.AdminLoginHistoryPage) },
      { path: 'quan-tri/nhat-ky', title: 'Nhật ký · Quản trị', canActivate: [adminGuard('audit')], loadComponent: () => import('./features/admin/audit-page').then(m => m.AdminAuditPage) },
      { path: 'quan-tri/cai-dat', title: 'Cài đặt bảo mật · Quản trị', canActivate: [adminGuard('settings')], loadComponent: () => import('./features/admin/settings-page').then(m => m.AdminSettingsPage) },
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
