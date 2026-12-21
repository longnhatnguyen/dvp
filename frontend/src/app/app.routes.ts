import { Routes } from '@angular/router';
import {
  adminRoute, anyTabGuard, authGuard, guestGuard, mustChangeGuard, redirectContainer, redirectHome, redirectOps, syncGuard, tabGuard, targetsGuard,
} from './core/auth-guards';
import { FAVORITE_TABS } from './core/tabs';
import { Shell } from './layout/shell';

const tabPage = () => import('./features/tab-page').then(m => m.TabPage);
const opsPage = () => import('./features/ops/ops-page').then(m => m.OpsPage);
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
        canActivate: [anyTabGuard(FAVORITE_TABS)],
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
      // Điều hành Container và Điều hành Ô tô (contract v1.19 mục 20.6): Hiện tại (`/api/live`) và Định kỳ (`/api/dashboard`).
      { path: 'dieu-hanh/container', pathMatch: 'full', redirectTo: redirectOps('opc') },
      { path: 'dieu-hanh/container/hien-tai', title: 'Hiện tại · Điều hành Container · Cảng Đình Vũ', data: { module: 'opc', mode: 'now' }, canActivate: [tabGuard('opc_now')], loadComponent: opsPage },
      { path: 'dieu-hanh/container/dinh-ky', title: 'Định kỳ · Điều hành Container · Cảng Đình Vũ', data: { module: 'opc', mode: 'period' }, canActivate: [tabGuard('opc_period')], loadComponent: opsPage },
      { path: 'dieu-hanh/o-to', pathMatch: 'full', redirectTo: redirectOps('opr') },
      { path: 'dieu-hanh/o-to/hien-tai', title: 'Hiện tại · Điều hành Ô tô · Cảng Đình Vũ', data: { module: 'opr', mode: 'now' }, canActivate: [tabGuard('opr_now')], loadComponent: opsPage },
      { path: 'dieu-hanh/o-to/dinh-ky', title: 'Định kỳ · Điều hành Ô tô · Cảng Đình Vũ', data: { module: 'opr', mode: 'period' }, canActivate: [tabGuard('opr_period')], loadComponent: opsPage },
      // Module chưa có dữ liệu: "Đang phát triển".
      // Hàng rời ẩn với mọi người cho tới khi có mã `bulk.*` (contract v1.15 mục 10): link cũ về trang đầu.
      { path: 'hang-roi', redirectTo: '/' },
      {
        path: 'vao-ra', title: 'Quản lý vào ra · Cảng Đình Vũ', canActivate: [tabGuard('gate')],
        loadComponent: () => import('./features/gate/gate-page').then(m => m.GatePage),
        data: { heading: 'Quản lý vào ra' },
      },
      {
        path: 'tai-chinh', title: 'Tài chính · Cảng Đình Vũ', canActivate: [tabGuard('finance')], loadComponent: comingSoon,
        data: { heading: 'Tài chính' },
      },
      {
        path: 'nhan-su', title: 'Nhân sự · Cảng Đình Vũ', canActivate: [tabGuard('workforce')], loadComponent: comingSoon,
        data: { heading: 'Nhân sự' },
      },
      // Trang quản trị: đường dẫn và quyền lấy từ ADMIN_PAGES (contract v1.16 mục 18.6), có spec ở auth-rules.spec.
      { ...adminRoute('users'), title: 'Tài khoản · Quản trị', loadComponent: () => import('./features/admin/users-page').then(m => m.AdminUsersPage) },
      { ...adminRoute('groups'), title: 'Nhóm người dùng · Quản trị', loadComponent: () => import('./features/admin/groups-page').then(m => m.AdminGroupsPage) },
      { ...adminRoute('roles'), title: 'Vai trò · Quản trị', loadComponent: () => import('./features/admin/roles-page').then(m => m.AdminRolesPage) },
      { ...adminRoute('org'), title: 'Phòng ban và chức vụ · Quản trị', loadComponent: () => import('./features/admin/org-page').then(m => m.AdminOrgPage) },
      { ...adminRoute('login-history'), title: 'Lịch sử đăng nhập · Quản trị', loadComponent: () => import('./features/admin/login-history-page').then(m => m.AdminLoginHistoryPage) },
      { ...adminRoute('audit'), title: 'Nhật ký · Quản trị', loadComponent: () => import('./features/admin/audit-page').then(m => m.AdminAuditPage) },
      { ...adminRoute('settings'), title: 'Cài đặt bảo mật · Quản trị', loadComponent: () => import('./features/admin/settings-page').then(m => m.AdminSettingsPage) },
      { path: 'quan-tri/dong-bo', title: 'Đồng bộ dữ liệu · Quản trị', canActivate: [syncGuard], loadComponent: () => import('./features/sync/sync-runs-page').then(m => m.SyncRunsPage) },
      { path: 'quan-tri/ke-hoach', title: 'Kế hoạch và định mức · Quản trị', canActivate: [targetsGuard], loadComponent: () => import('./features/ops/targets-page').then(m => m.TargetsPage) },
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
