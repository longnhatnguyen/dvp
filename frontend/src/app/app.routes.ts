import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/auth-guards';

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
  { path: '', pathMatch: 'full', redirectTo: 'tong-quan' },
  {
    path: 'tong-quan',
    title: 'Tổng quan · Cảng Đình Vũ',
    loadComponent: () => import('./features/overview-page').then(m => m.OverviewPage),
  },
  {
    path: 'san-luong',
    title: 'Sản lượng · Cảng Đình Vũ',
    data: { tab: 'throughput' },
    loadComponent: () => import('./features/tab-page').then(m => m.TabPage),
  },
  {
    path: 'khai-thac',
    title: 'Hiệu suất khai thác · Cảng Đình Vũ',
    data: { tab: 'operations' },
    loadComponent: () => import('./features/tab-page').then(m => m.TabPage),
  },
  {
    path: 'nhan-su',
    title: 'Nhân sự & Lương · Cảng Đình Vũ',
    data: { tab: 'workforce' },
    loadComponent: () => import('./features/tab-page').then(m => m.TabPage),
  },
  {
    path: 'tai-chinh',
    title: 'Tài chính · Cảng Đình Vũ',
    data: { tab: 'finance' },
    loadComponent: () => import('./features/tab-page').then(m => m.TabPage),
  },
  { path: '**', redirectTo: 'tong-quan' },
];
