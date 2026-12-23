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
  // Contract v1.19 mục 20.6. Không thuộc LIVE_TABS: có thanh điều khiển riêng, không dùng thanh lọc chung. Có trong FAVORITE_TABS.
  { id: 'opc_now', path: 'dieu-hanh/container/hien-tai', label: 'Container · Hiện tại', shortLabel: 'Hiện tại', icon: 'anchor' },
  { id: 'opc_period', path: 'dieu-hanh/container/dinh-ky', label: 'Container · Định kỳ', shortLabel: 'Định kỳ', icon: 'anchor' },
  { id: 'opr_now', path: 'dieu-hanh/o-to/hien-tai', label: 'RoRo · Hiện tại', shortLabel: 'Hiện tại', icon: 'car' },
  { id: 'opr_period', path: 'dieu-hanh/o-to/dinh-ky', label: 'RoRo · Định kỳ', shortLabel: 'Định kỳ', icon: 'car' },
  // Contract v1.21: module Quản lý vào ra (ghi lượt bằng CCCD, tra cứu, thống kê).
  { id: 'gate', path: 'vao-ra', label: 'Quản lý vào ra', shortLabel: 'Vào ra', icon: 'logIn' },
  { id: 'workforce', path: 'nhan-su', label: 'Nhân sự & Lương', shortLabel: 'Nhân sự', icon: 'users' },
  { id: 'finance', path: 'tai-chinh', label: 'Tài chính', shortLabel: 'Tài chính', icon: 'wallet' },
];

/**
 * Tab đã có số TOS (Function List, CR7 17/12): Tổng quan, module Container và RoRo (contract v1.7). Tài chính, Nhân sự
 * chưa có nguồn dữ liệu nên là trang "Đang phát triển", không có thanh chọn kỳ.
 */
export const LIVE_TABS: readonly TabId[] = ['overview', 'throughput', 'roro', 'operations'];

/** Tab có thẻ đưa được vào Yêu thích (contract 17.3, v1.19 mục 20.4): tab số liệu và 4 màn Điều hành. */
export const FAVORITE_TABS: readonly TabId[] = [...LIVE_TABS, 'opc_now', 'opc_period', 'opr_now', 'opr_period'];
/** Màn Hiện tại: số lấy từ `GET /api/live/{tab}`, không theo kỳ. */
export const LIVE_NOW_TABS: readonly TabId[] = ['opc_now', 'opr_now'];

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
  /** Không hiện trên menu, route vẫn còn: Container, RoRo cũ (user chốt 21/12); Quản lý vào ra, Tài chính tạm chưa dùng (user chốt 23/12). */
  hidden?: true;
}

/** Thứ tự menu: Tổng quan · Container · RoRo · Điều hành Container · Điều hành Ô tô · Quản lý vào ra · Tài chính · Nhân sự. Hàng rời ẩn cho tới khi có mã `bulk.*` (contract v1.15 mục 10). */
export const MODULES: readonly ModuleInfo[] = [
  { key: 'overview', path: 'tong-quan', label: 'Tổng quan', shortLabel: 'Tổng quan', icon: 'dashboard', tabs: ['overview'] },
  { key: 'container', module: 'container', path: 'container', label: 'Container', shortLabel: 'Container', icon: 'container', tabs: ['throughput', 'operations'], hidden: true },
  { key: 'roro', module: 'roro', path: 'roro', label: 'RoRo', shortLabel: 'RoRo', icon: 'car', tabs: ['roro'], hidden: true },
  { key: 'opc', module: 'opc', path: 'dieu-hanh/container', label: 'Container', shortLabel: 'Container', icon: 'anchor', tabs: ['opc_now', 'opc_period'] },
  { key: 'opr', module: 'opr', path: 'dieu-hanh/o-to', label: 'RoRo', shortLabel: 'RoRo', icon: 'car', tabs: ['opr_now', 'opr_period'] },
  { key: 'gate', module: 'gate', path: 'vao-ra', label: 'Quản lý vào ra', shortLabel: 'Vào ra', icon: 'logIn', tabs: ['gate'], hidden: true },
  { key: 'finance', module: 'finance', path: 'tai-chinh', label: 'Tài chính', shortLabel: 'Tài chính', icon: 'wallet', tabs: ['finance'], soon: true, hidden: true },
  { key: 'workforce', module: 'hr', path: 'nhan-su', label: 'Nhân sự', shortLabel: 'Nhân sự', icon: 'users', tabs: ['workforce'], soon: true },
];

/** Hai tab con của module Container. */
export const CONTAINER_TABS: readonly TabId[] = ['throughput', 'operations'];

export function visibleModules(tabs: readonly TabId[], modules?: readonly string[] | null): ModuleInfo[] {
  return MODULES.filter(m => !m.hidden && (m.module && modules ? modules.includes(m.module) : m.tabs.some(t => tabs.includes(t))));
}

/**
 * Mục menu "đang chọn" chỉ so đường dẫn, bỏ qua query (kỳ, so sánh). Mặc định của routerLinkActive so cả query:
 * link giữ query cũ (vd period=month) nên đổi kỳ sang tuần thì gạch chân/tô nền của mục đang xem biến mất.
 */
export const NAV_ACTIVE = { paths: 'subset', queryParams: 'ignored', matrixParams: 'ignored', fragment: 'ignored' } as const;

/** Hai module Điều hành (contract v1.19 mục 20.6): mỗi module có màn Hiện tại và Định kỳ. */
export type OpsModule = 'opc' | 'opr';
export type OpsMode = 'now' | 'period';

export interface OpsModuleInfo {
  module: OpsModule;
  /** Nhãn tab module trên thanh điều khiển. */
  label: string;
  path: string;
  now: TabId;
  period: TabId;
}

export const OPS_MODULES: readonly OpsModuleInfo[] = [
  { module: 'opc', label: 'Container', path: 'dieu-hanh/container', now: 'opc_now', period: 'opc_period' },
  { module: 'opr', label: 'RoRo', path: 'dieu-hanh/o-to', now: 'opr_now', period: 'opr_period' },
];

export function opsTab(module: OpsModule, mode: OpsMode): TabId {
  const m = OPS_MODULES.find(x => x.module === module)!;
  return mode === 'now' ? m.now : m.period;
}
