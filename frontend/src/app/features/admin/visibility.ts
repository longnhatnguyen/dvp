// "Tài khoản này sẽ thấy gì", tính thuần từ quyền và phòng ban theo contract mục 4 (và mục 8 về phạm vi lương).
// Không import Angular, để chạy spec bằng esbuild + node:test.

export type DataTab = 'overview' | 'throughput' | 'operations' | 'workforce' | 'finance';
export type AdminPage = 'users' | 'roles' | 'audit';

export interface Visibility {
  /** Theo thứ tự của contract: overview, throughput, operations, workforce, finance. */
  tabs: DataTab[];
  workforceScope: 'all' | 'own' | null;
  admin: AdminPage[];
  /** Có tab:workforce:own mà chưa có phòng ban: server trả errors.departmentCode (contract mục 6). */
  needsDepartment: boolean;
  /** Có `data:sync`: thấy nút Đồng bộ, trang lịch sử đồng bộ và kỳ ghi nhận (contract v1.4 mục 4, 5). */
  sync: boolean;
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

export function computeVisibility(perms: ReadonlySet<string>, departmentCode: string | null): Visibility {
  const workforceScope = perms.has('tab:workforce:all') ? 'all' : perms.has('tab:workforce:own') && departmentCode ? 'own' : null;
  const others: DataTab[] = [];
  if (perms.has('tab:throughput')) others.push('throughput');
  if (perms.has('tab:operations')) others.push('operations');
  if (workforceScope) others.push('workforce');
  if (perms.has('tab:finance')) others.push('finance');
  const admin = (['users', 'roles', 'audit'] as const).filter(a => perms.has(`admin:${a}`));
  return {
    tabs: others.length ? ['overview', ...others] : [],
    workforceScope,
    admin,
    needsDepartment: perms.has('tab:workforce:own') && !departmentCode,
    sync: perms.has('data:sync'),
  };
}

export interface VisibilityDiff {
  added: string[];
  removed: string[];
}

/** So hai danh sách nhãn đã hiển thị (màn, trang quản trị, phạm vi lương) để báo "Thêm"/"Mất". */
export function diffLabels(before: readonly string[], after: readonly string[]): VisibilityDiff {
  return { added: after.filter(x => !before.includes(x)), removed: before.filter(x => !after.includes(x)) };
}
