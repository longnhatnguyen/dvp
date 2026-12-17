import { IconName } from '../shared/icon';
import type { ModuleCode } from './auth-rules';
import { TabId } from './models';

/** Màn số liệu (`me.tabs`, contract mục 4.2, 10). Đường dẫn là nơi số của tab đó hiện ra. */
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

/**
 * Một mục menu theo module của Function List. Hiện theo `me.modules` (contract v1.9 mục 10); Tổng quan theo tab `overview`.
 * API cũ chưa có `modules` thì theo `tabs`.
 */
export interface ModuleInfo {
  key: string;
  /** Mã module của `me.modules`; Tổng quan không có. */
  module?: ModuleCode;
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
  { key: 'container', module: 'container', path: 'container', label: 'Container', shortLabel: 'Container', icon: 'container', tabs: ['throughput', 'operations'] },
  { key: 'roro', module: 'roro', path: 'roro', label: 'RoRo', shortLabel: 'RoRo', icon: 'car', tabs: ['roro'] },
  // Contract v1.9 mục 10: Hàng rời chưa có mã quyền (chưa có báo cáo), hiện khi có module `container`.
  { key: 'bulk', module: 'container', path: 'hang-roi', label: 'Hàng rời', shortLabel: 'Hàng rời', icon: 'package', tabs: ['throughput', 'operations'], soon: true },
  { key: 'finance', module: 'finance', path: 'tai-chinh', label: 'Tài chính', shortLabel: 'Tài chính', icon: 'wallet', tabs: ['finance'], soon: true },
  { key: 'workforce', module: 'hr', path: 'nhan-su', label: 'Nhân sự', shortLabel: 'Nhân sự', icon: 'users', tabs: ['workforce'], soon: true },
];

/** Hai tab con của module Container. */
export const CONTAINER_TABS: readonly TabId[] = ['throughput', 'operations'];

export function visibleModules(tabs: readonly TabId[], modules?: readonly string[] | null): ModuleInfo[] {
  return MODULES.filter(m => (m.module && modules ? modules.includes(m.module) : m.tabs.some(t => tabs.includes(t))));
}

/**
 * Mục menu "đang chọn" chỉ so đường dẫn, bỏ qua query (kỳ, so sánh). Mặc định của routerLinkActive so cả query:
 * link giữ query cũ (vd period=month) nên đổi kỳ sang tuần thì gạch chân/tô nền của mục đang xem biến mất.
 */
export const NAV_ACTIVE = { paths: 'subset', queryParams: 'ignored', matrixParams: 'ignored', fragment: 'ignored' } as const;
