import { IconName } from '../shared/icon';
import { TabId } from './models';

/** Màn số liệu theo quyền `tab:*` (contract mục 4). Đường dẫn là nơi số của tab đó hiện ra. */
export interface TabInfo {
  id: TabId;
  path: string;
  label: string;
  shortLabel: string;
  icon: IconName;
}

export const TABS: TabInfo[] = [
  { id: 'overview', path: 'tong-quan', label: 'Tổng quan', shortLabel: 'Tổng quan', icon: 'dashboard' },
  { id: 'throughput', path: 'container/san-luong', label: 'Sản lượng', shortLabel: 'Sản lượng', icon: 'container' },
  { id: 'operations', path: 'container/khai-thac', label: 'Hiệu suất khai thác', shortLabel: 'Khai thác', icon: 'gauge' },
  { id: 'workforce', path: 'nhan-su', label: 'Nhân sự & Lương', shortLabel: 'Nhân sự', icon: 'users' },
  { id: 'finance', path: 'tai-chinh', label: 'Tài chính', shortLabel: 'Tài chính', icon: 'wallet' },
];

/**
 * Tab đã có số TOS (Function List, CR7 17/12): Tổng quan và module Container. Tài chính, Nhân sự chưa có nguồn
 * dữ liệu nên là trang "Đang phát triển", không có thanh chọn kỳ.
 */
export const LIVE_TABS: readonly TabId[] = ['overview', 'throughput', 'operations'];

export function tabPath(id: TabId): string {
  return '/' + (TABS.find(t => t.id === id)?.path ?? 'tong-quan');
}

/** Một mục menu theo module của Function List. Hiện khi người xem có ít nhất một tab trong `tabs`. */
export interface ModuleInfo {
  key: string;
  path: string;
  label: string;
  shortLabel: string;
  icon: IconName;
  tabs: readonly TabId[];
}

/** Thứ tự menu: Tổng quan · Container · RoRo · Hàng rời · Tài chính · Nhân sự. */
export const MODULES: readonly ModuleInfo[] = [
  { key: 'overview', path: 'tong-quan', label: 'Tổng quan', shortLabel: 'Tổng quan', icon: 'dashboard', tabs: ['overview'] },
  { key: 'container', path: 'container', label: 'Container', shortLabel: 'Container', icon: 'container', tabs: ['throughput', 'operations'] },
  // RoRo và hàng rời là hàng hoá như container: tạm theo quyền xem sản lượng/khai thác tới khi có phân quyền theo module (phase 3).
  { key: 'roro', path: 'roro', label: 'RoRo', shortLabel: 'RoRo', icon: 'car', tabs: ['throughput', 'operations'] },
  { key: 'bulk', path: 'hang-roi', label: 'Hàng rời', shortLabel: 'Hàng rời', icon: 'package', tabs: ['throughput', 'operations'] },
  { key: 'finance', path: 'tai-chinh', label: 'Tài chính', shortLabel: 'Tài chính', icon: 'wallet', tabs: ['finance'] },
  { key: 'workforce', path: 'nhan-su', label: 'Nhân sự', shortLabel: 'Nhân sự', icon: 'users', tabs: ['workforce'] },
];

/** Hai tab con của module Container. */
export const CONTAINER_TABS: readonly TabId[] = ['throughput', 'operations'];

export function visibleModules(tabs: readonly TabId[]): ModuleInfo[] {
  return MODULES.filter(m => m.tabs.some(t => tabs.includes(t)));
}
