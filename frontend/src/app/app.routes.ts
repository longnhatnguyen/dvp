import { Routes } from '@angular/router';
import { adminGuard, anyTabGuard, authGuard, guestGuard, mustChangeGuard, redirectContainer, redirectHome, syncGuard, tabGuard } from './core/auth-guards';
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
      // Module Container (Function List): 2 tab con, mỗi tab một endpoint như trước (throughput, operations).
      { path: 'container', pathMatch: 'full', redirectTo: redirectContainer },
      { path: 'container/san-luong', title: 'Sản lượng · Container · Cảng Đình Vũ', data: { tab: 'throughput' }, canActivate: [tabGuard('throughput')], loadComponent: tabPage },
      { path: 'container/khai-thac', title: 'Hiệu suất khai thác · Container · Cảng Đình Vũ', data: { tab: 'operations' }, canActivate: [tabGuard('operations')], loadComponent: tabPage },
      // Đường dẫn cũ: giữ cho link đã chia sẻ.
      { path: 'san-luong', redirectTo: 'container/san-luong' },
      { path: 'khai-thac', redirectTo: 'container/khai-thac' },
      // Module chưa có dữ liệu: "Đang phát triển".
      {
        path: 'roro', title: 'RoRo · Cảng Đình Vũ', canActivate: [anyTabGuard(['throughput', 'operations'])], loadComponent: comingSoon,
        data: { heading: 'RoRo', text: 'Báo cáo xe RoRo (số xe, khối lượng) theo tháng, hãng và chuyến tàu đang được hoàn thiện. Số liệu RoRo đã được đồng bộ từ TOS.' },
      },
      {
        path: 'hang-roi', title: 'Hàng rời · Cảng Đình Vũ', canActivate: [anyTabGuard(['throughput', 'operations'])], loadComponent: comingSoon,
        data: { heading: 'Hàng rời', text: 'Số liệu hàng rời sẽ nhập từ file Excel. Chức năng nhập đang chờ mẫu file từ phòng nghiệp vụ.' },
      },
      {
        path: 'tai-chinh', title: 'Tài chính · Cảng Đình Vũ', canActivate: [tabGuard('finance')], loadComponent: comingSoon,
        data: { heading: 'Tài chính', text: 'Chưa có nguồn số liệu tài chính đầy đủ (chi phí, lợi nhuận). Màn này sẽ mở khi có nguồn từ phần mềm kế toán.' },
      },
      {
        path: 'nhan-su', title: 'Nhân sự · Cảng Đình Vũ', canActivate: [tabGuard('workforce')], loadComponent: comingSoon,
        data: { heading: 'Nhân sự', text: 'Chưa có nguồn số liệu nhân sự và lương theo phòng ban. Màn này sẽ mở khi có nguồn từ hệ thống nhân sự.' },
      },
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
