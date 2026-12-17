import { inject } from '@angular/core';
import { CanActivateFn, Params, RedirectFunction, Router, UrlTree } from '@angular/router';
import { AuthService, trangParam } from './auth';
import { AdminArea, CHANGE_PASSWORD_PATH, FORBIDDEN_PATH, LOGIN_PATH, safeReturnUrl } from './auth-rules';
import { TabId } from './models';
import { CONTAINER_TABS, TABS, tabPath } from './tabs';

/** Chưa đăng nhập thì sang `/dang-nhap?returnUrl=…`. */
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  if (auth.me()) return true;
  // Chưa biết đã đăng nhập hay chưa (máy chủ không trả lời): ở lại, App hiện "Không kết nối được máy chủ".
  if (auth.unavailable()) return false;
  return inject(Router).createUrlTree([LOGIN_PATH], { queryParams: { returnUrl: safeReturnUrl(state.url) } });
};

/** Đang bị bắt đổi mật khẩu thì chỉ được ở `/doi-mat-khau` (contract mục 2). */
export const mustChangeGuard: CanActivateFn = (_route, state) =>
  inject(AuthService).me()?.mustChangePassword
    ? inject(Router).createUrlTree([CHANGE_PASSWORD_PATH], { queryParams: { returnUrl: safeReturnUrl(state.url) } })
    : true;

/** Trang đăng nhập: đã đăng nhập thì về trang đầu. */
export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.me() ? inject(Router).parseUrl(auth.homePath()) : true;
};

export function tabGuard(tab: TabId): CanActivateFn {
  return (_route, state) => inject(AuthService).canView(tab) || forbiddenTree(state.url);
}

/** Module có nhiều tab (Container, RoRo, Hàng rời): mở được khi có ít nhất một tab. */
export function anyTabGuard(tabs: readonly TabId[]): CanActivateFn {
  return (_route, state) => tabs.some(t => inject(AuthService).canView(t)) || forbiddenTree(state.url);
}

/** `/container` chuyển sang tab con đầu tiên được phép, giữ query của bộ lọc kỳ. */
export const redirectContainer: RedirectFunction = ({ queryParams }) => {
  const auth = inject(AuthService);
  const tab = CONTAINER_TABS.find(t => auth.canView(t)) ?? 'throughput';
  return inject(Router).createUrlTree([tabPath(tab)], { queryParams: queryParams as Params });
};

export function adminGuard(area: AdminArea): CanActivateFn {
  return (_route, state) => inject(AuthService).canAdmin(area) || forbiddenTree(state.url);
}

/** Trang đồng bộ và kỳ ghi nhận: cần `data:sync` (contract v1.4, `me.canSyncData`). */
export const syncGuard: CanActivateFn = (_route, state) => inject(AuthService).canSyncData() || forbiddenTree(state.url);

function forbiddenTree(url: string): UrlTree {
  return inject(Router).createUrlTree([FORBIDDEN_PATH], { queryParams: { trang: trangParam(url) } });
}

/**
 * Route `''` chuyển về trang đầu. Giữ query của bộ lọc khi trang đầu là màn số liệu,
 * để link `/?period=quarter` vẫn mở đúng kỳ.
 */
export const redirectHome: RedirectFunction = ({ queryParams }) => {
  const home = inject(AuthService).homePath();
  const toDataTab = TABS.some(t => '/' + t.path === home);
  return inject(Router).createUrlTree([home], { queryParams: toDataTab ? (queryParams as Params) : {} });
};
