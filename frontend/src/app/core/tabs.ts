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
  { id: 'roro', path: 'roro', label: 'RoRo', shortLabel: 'RoRo', icon: 'car' },
  { id: 'operations', path: 'container/khai-thac', label: 'Hiệu suất khai thác', shortLabel: 'Khai thác', icon: 'gauge' },
  { id: 'workforce', path: 'nhan-su', label: 'Nhân sự & Lương', shortLabel: 'Nhân sự', icon: 'users' },
  { id: 'finance', path: 'tai-chinh', label: 'Tài chính', shortLabel: 'Tài chính', icon: 'wallet' },
];

/**
 * Tab đã có số TOS (Function List, CR7 17/12): Tổng quan, module Container và RoRo (contract v1.7). Tài chính, Nhân sự
 * chưa có nguồn dữ liệu nên là trang "Đang phát triển", không có thanh chọn kỳ.
 */
export const LIVE_TABS: readonly TabId[] = ['overview', 'throughput', 'roro', 'operations'];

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
  /** Module chưa có số (trang "Đang phát triển"): trên điện thoại không chiếm chỗ ở thanh đáy. */
  soon?: true;
}

/** Thứ tự menu: Tổng quan · Container · RoRo · Hàng rời · Tài chính · Nhân sự. */
export const MODULES: readonly ModuleInfo[] = [
  { key: 'overview', path: 'tong-quan', label: 'Tổng quan', shortLabel: 'Tổng quan', icon: 'dashboard', tabs: ['overview'] },
  { key: 'container', path: 'container', label: 'Container', shortLabel: 'Container', icon: 'container', tabs: ['throughput', 'operations'] },
  // Contract v1.7: tab `roro` có khi có `tab:throughput` (tạm tới phase 3).
  { key: 'roro', path: 'roro', label: 'RoRo', shortLabel: 'RoRo', icon: 'car', tabs: ['roro'] },
  // Hàng rời là hàng hoá như container: tạm theo quyền xem sản lượng/khai thác tới khi có phân quyền theo module (phase 3).
  { key: 'bulk', path: 'hang-roi', label: 'Hàng rời', shortLabel: 'Hàng rời', icon: 'package', tabs: ['throughput', 'operations'], soon: true },
  { key: 'finance', path: 'tai-chinh', label: 'Tài chính', shortLabel: 'Tài chính', icon: 'wallet', tabs: ['finance'], soon: true },
  { key: 'workforce', path: 'nhan-su', label: 'Nhân sự', shortLabel: 'Nhân sự', icon: 'users', tabs: ['workforce'], soon: true },
];

/** Hai tab con của module Container. */
export const CONTAINER_TABS: readonly TabId[] = ['throughput', 'operations'];

export function visibleModules(tabs: readonly TabId[]): ModuleInfo[] {
  return MODULES.filter(m => m.tabs.some(t => tabs.includes(t)));
}
