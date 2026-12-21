// "Tài khoản này sẽ thấy gì", tính thuần từ quyền và phòng ban theo contract mục 4 (và mục 8 về phạm vi lương).
// Không import Angular, để chạy spec bằng esbuild + node:test.

export type DataTab =
  | 'overview' | 'throughput' | 'roro' | 'operations' | 'workforce' | 'finance'
  /** Contract v1.19 mục 20.2. */
  | 'opc_now' | 'opc_period' | 'opr_now' | 'opr_period'
  /** Contract v1.20. */
  | 'gate';
export type AdminPage = 'users' | 'groups' | 'roles' | 'org' | 'audit' | 'settings';
export type DataModule = 'container' | 'roro' | 'opc' | 'opr' | 'gate' | 'finance' | 'hr';

export interface Visibility {
  /** Theo thứ tự của contract mục 4.2: overview, throughput, roro, operations, workforce, finance. */
  tabs: DataTab[];
  /** Module có ít nhất 1 màn xem được, thứ tự container, roro, finance, hr (contract v1.9 mục 4.2). */
  modules: DataModule[];
  workforceScope: 'all' | 'own' | null;
  admin: AdminPage[];
  /** Có `hr.scope.own` mà chưa có phòng ban: server trả errors.departmentCode (contract mục 6). */
  needsDepartment: boolean;
  /** Có `data.sync`: thấy nút Đồng bộ, trang lịch sử đồng bộ và kỳ ghi nhận (contract v1.9 mục 4). */
  sync: boolean;
  /** Có `data.targets`: thấy màn Kế hoạch và định mức (contract v1.19 mục 20.5). */
  targets: boolean;
}

export interface RoleLike {
  id: string;
  permissions: readonly string[];
}

/** Hợp quyền của các vai trò được chọn (contract mục 4: quyền hiệu lực là hợp quyền mọi vai trò). */
export function permissionsOf(roleIds: readonly string[], roles: readonly RoleLike[]): Set<string> {
  const ids = new Set(roleIds);
  return new Set(roles.filter(r => ids.has(r.id)).flatMap(r => r.permissions));
}

/**
 * Màn xem được khi có ít nhất 1 mã `.view` của màn đó (contract v1.9 mục 4.2). Màn của báo cáo suy từ mã:
 * `container.tp_*` là Sản lượng, `container.op_*` là Khai thác, `roro.*`, `finance.*`, `hr.*` mỗi module một màn.
 */
export function computeVisibility(perms: ReadonlySet<string>, departmentCode: string | null): Visibility {
  const views = [...perms].filter(c => c.endsWith('.view'));
  const sees = (prefix: string) => views.some(c => c.startsWith(prefix));
  const workforceScope = perms.has('hr.scope.all') ? 'all' : perms.has('hr.scope.own') && departmentCode ? 'own' : null;
  const others: DataTab[] = [];
  if (sees('container.tp_')) others.push('throughput');
  if (sees('roro.')) others.push('roro');
  if (sees('container.op_')) others.push('operations');
  // v1.19: thứ tự tabs overview, throughput, roro, operations, opc_now, opc_period, opr_now, opr_period, gate (v1.20), workforce, finance.
  if (sees('opc.now_')) others.push('opc_now');
  if (sees('opc.pd_')) others.push('opc_period');
  if (sees('opr.now_')) others.push('opr_now');
  if (sees('opr.pd_')) others.push('opr_period');
  // Gate (contract v1.21): `gate.scan` (ghi lượt, không phải `.view`) cũng mở tab gate, nhưng một mình nó không mở Tổng quan.
  const gateScanOnly = !sees('gate.') && perms.has('gate.scan');
  if (sees('gate.')) others.push('gate');
  if (sees('hr.') && workforceScope) others.push('workforce');
  if (sees('finance.')) others.push('finance');
  const modules: DataModule[] = [];
  if (others.includes('throughput') || others.includes('operations')) modules.push('container');
  if (others.includes('roro')) modules.push('roro');
  if (others.includes('opc_now') || others.includes('opc_period')) modules.push('opc');
  if (others.includes('opr_now') || others.includes('opr_period')) modules.push('opr');
  if (others.includes('gate') || gateScanOnly) modules.push('gate');
  if (others.includes('finance')) modules.push('finance');
  if (others.includes('workforce')) modules.push('hr');
  // Thứ tự trang quản trị của contract v1.16 mục 18.6.
  const admin = (['users', 'groups', 'roles', 'org', 'audit', 'settings'] as const).filter(a => perms.has(`admin:${a}`));
  return {
    tabs: others.length ? ['overview', ...insertGate(others, gateScanOnly)] : gateScanOnly ? ['gate'] : [],
    modules,
    workforceScope,
    admin,
    needsDepartment: perms.has('hr.scope.own') && !departmentCode,
    sync: perms.has('data.sync'),
    targets: perms.has('data.targets'),
  };
}

/** Chèn `gate` đúng thứ tự (trước workforce, finance) khi chỉ có `gate.scan`. */
function insertGate(tabs: DataTab[], add: boolean): DataTab[] {
  if (!add) return tabs;
  const i = tabs.findIndex(t => t === 'workforce' || t === 'finance');
  return i < 0 ? [...tabs, 'gate'] : [...tabs.slice(0, i), 'gate', ...tabs.slice(i)];
}

export interface VisibilityDiff {
  added: string[];
  removed: string[];
}

/** So hai danh sách nhãn đã hiển thị (màn, trang quản trị, phạm vi lương) để báo "Thêm"/"Mất". */
export function diffLabels(before: readonly string[], after: readonly string[]): VisibilityDiff {
  return { added: after.filter(x => !before.includes(x)), removed: before.filter(x => !after.includes(x)) };
}
