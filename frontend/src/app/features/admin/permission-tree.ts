// Cây quyền 3 cấp module → báo cáo → thao tác (contract v1.9 mục 4, 6). Luật thuần của giao diện vai trò,
// không import Angular để chạy spec bằng esbuild + node:test. Danh mục lấy từ `GET /api/admin/permissions`, không chép tay.

export type PermStatus = 'active' | 'coming_soon';

export interface PermAction {
  code: string;
  name: string;
  status: PermStatus;
}
export interface PermLeaf {
  code: string;
  action: string;
}
export interface PermReport {
  code: string;
  name: string;
  permissions: PermLeaf[];
}
export interface PermScreen {
  code: string;
  name: string;
  reports: PermReport[];
}
export interface PermNamed {
  code: string;
  name: string;
}
export interface PermModule {
  code: string;
  name: string;
  status: PermStatus;
  screens: PermScreen[];
  /** Phạm vi Nhân sự; module khác null. */
  scope: PermNamed[] | null;
}
export interface PermGroup {
  code: string;
  name: string;
  permissions: PermNamed[];
}
/** PermissionTreeDto. Thứ tự mảng là thứ tự hiển thị và thứ tự gửi lên. */
export interface PermissionTree {
  actions: PermAction[];
  modules: PermModule[];
  groups: PermGroup[];
}

export type Tri = 'all' | 'some' | 'none';

/** Tra cứu dựng một lần từ cây: thứ tự danh mục và cặp Xem ↔ Xuất của từng báo cáo. */
export interface TreeIndex {
  /** Mọi mã tick được, theo thứ tự cây: lá báo cáo, phạm vi, rồi các nhóm. */
  order: string[];
  known: ReadonlySet<string>;
  /** Mã `.export` → mã `.view` cùng báo cáo. */
  viewOf: ReadonlyMap<string, string>;
  /** Mã `.view` → mã `.export` cùng báo cáo. */
  exportOf: ReadonlyMap<string, string>;
}

export function reportsOf(m: PermModule): PermReport[] {
  return m.screens.flatMap(s => s.reports);
}

/** Mã lá của các báo cáo; `action` lọc theo một cột. Module "Đang phát triển" không có mã. */
export function leavesOf(reports: readonly PermReport[], action?: string): string[] {
  return reports.flatMap(r => r.permissions.filter(p => !action || p.action === action).map(p => p.code));
}

export function indexTree(tree: PermissionTree): TreeIndex {
  const order: string[] = [];
  const viewOf = new Map<string, string>();
  const exportOf = new Map<string, string>();
  for (const m of tree.modules) {
    for (const r of reportsOf(m)) {
      const view = r.permissions.find(p => p.action === 'view')?.code;
      for (const p of r.permissions) {
        order.push(p.code);
        if (view && p.action === 'export') {
          viewOf.set(p.code, view);
          exportOf.set(view, p.code);
        }
      }
    }
    for (const s of m.scope ?? []) order.push(s.code);
  }
  for (const g of tree.groups) for (const p of g.permissions) order.push(p.code);
  return { order, known: new Set(order), viewOf, exportOf };
}

/** Trạng thái của ô chọn cấp module, màn hay cột: đủ, một phần, không. Nhánh không có mã nào là `none`. */
export function triState(perms: ReadonlySet<string>, codes: readonly string[]): Tri {
  const n = codes.filter(c => perms.has(c)).length;
  return n === 0 ? 'none' : n === codes.length ? 'all' : 'some';
}

/**
 * Tick hoặc bỏ một nhóm mã (một ô lá, một báo cáo, một màn, một module hay một cột). Tick Xuất thì tự tick Xem cùng báo cáo;
 * bỏ Xem thì bỏ luôn Xuất (contract v1.9 mục 6). Trả Set mới, không sửa Set cũ.
 */
export function applyToggle(perms: ReadonlySet<string>, codes: readonly string[], on: boolean, idx: TreeIndex): Set<string> {
  const next = new Set(perms);
  for (const c of codes) {
    if (!idx.known.has(c)) continue;
    if (on) {
      next.add(c);
      const view = idx.viewOf.get(c);
      if (view) next.add(view);
    } else {
      next.delete(c);
      const exp = idx.exportOf.get(c);
      if (exp) next.delete(exp);
    }
  }
  return next;
}

/** Ô chọn cấp nhóm: đang đủ thì bỏ hết, còn lại (một phần hoặc không) thì tick hết. */
export function toggleGroup(perms: ReadonlySet<string>, codes: readonly string[], idx: TreeIndex): Set<string> {
  return applyToggle(perms, codes, triState(perms, codes) !== 'all', idx);
}

/**
 * Ô đầu cột của một thao tác. Cột Xem như ô nhóm (một phần → chọn hết). Cột Xuất Excel: chỉ khi chưa có mã nào mới chọn hết
 * (kéo theo Xem); đang một phần hay đủ thì bỏ hết Xuất. Lý do: bấm ô Xuất không bao giờ được âm thầm cấp thêm Xem khi người
 * dùng đang có ý gỡ (CR7 chốt 17/12/2026).
 */
export function toggleColumn(perms: ReadonlySet<string>, codes: readonly string[], action: string, idx: TreeIndex): Set<string> {
  if (action !== 'export') return toggleGroup(perms, codes, idx);
  return applyToggle(perms, codes, triState(perms, codes) === 'none', idx);
}

/** Chọn phạm vi Nhân sự: radio, nên không bao giờ có cả hai. `null` là không chọn phạm vi nào. */
export function setScope(perms: ReadonlySet<string>, m: PermModule, code: string | null): Set<string> {
  const next = new Set(perms);
  for (const s of m.scope ?? []) next.delete(s.code);
  if (code && (m.scope ?? []).some(s => s.code === code)) next.add(code);
  return next;
}

export function scopeOf(perms: ReadonlySet<string>, m: PermModule): string | null {
  return (m.scope ?? []).find(s => perms.has(s.code))?.code ?? null;
}

/** Mã đang có mà danh mục không còn (vd mã lạ sót lại sau nâng cấp): không gửi lên, kẻo server trả 400. */
export function unknownCodes(perms: ReadonlySet<string>, idx: TreeIndex): string[] {
  return [...perms].filter(c => !idx.known.has(c));
}

/** Payload `permissions`: chỉ mã có trong cây, theo thứ tự cây. */
export function toPayload(perms: ReadonlySet<string>, idx: TreeIndex): string[] {
  return idx.order.filter(c => perms.has(c));
}

/** Module có phạm vi (Nhân sự) mà đã tick báo cáo nhưng chưa chọn phạm vi: server trả 400, báo trước trên form. */
export function missingScope(perms: ReadonlySet<string>, tree: PermissionTree): PermModule[] {
  return tree.modules.filter(m => m.scope?.length && leavesOf(reportsOf(m)).some(c => perms.has(c)) && !scopeOf(perms, m));
}

const ACTION_WORD: Record<string, string> = { view: 'xem', export: 'xuất' };

/**
 * Tóm tắt thay đổi so với bản đang lưu, theo module. Module đổi ít báo cáo thì ghi tên từng báo cáo kèm thao tác,
 * đổi nhiều thì chỉ ghi số báo cáo, để khối "Trước khi lưu" không dài cả trang.
 */
export function treeChanges(tree: PermissionTree, before: ReadonlySet<string>, after: ReadonlySet<string>, maxNamed = 3): string[] {
  const out: string[] = [];
  for (const m of tree.modules) {
    const added: string[] = [];
    const removed: string[] = [];
    for (const r of reportsOf(m)) {
      const acts = (pick: (c: string) => boolean) => r.permissions.filter(p => pick(p.code)).map(p => ACTION_WORD[p.action] ?? p.action);
      const plus = acts(c => after.has(c) && !before.has(c));
      const minus = acts(c => before.has(c) && !after.has(c));
      if (plus.length) added.push(`${r.name} (${plus.join(', ')})`);
      if (minus.length) removed.push(`${r.name} (${minus.join(', ')})`);
    }
    const list = (xs: string[]) => (xs.length > maxNamed ? `${xs.length} báo cáo` : xs.join('; '));
    if (added.length) out.push(`${m.name}: thêm ${list(added)}`);
    if (removed.length) out.push(`${m.name}: bỏ ${list(removed)}`);
    const sb = scopeOf(before, m);
    const sa = scopeOf(after, m);
    if (sb !== sa) {
      const name = (c: string | null) => m.scope?.find(s => s.code === c)?.name ?? 'Không';
      out.push(`${m.name}, phạm vi: ${name(sb)} → ${name(sa)}`);
    }
  }
  for (const g of tree.groups) {
    const plus = g.permissions.filter(p => after.has(p.code) && !before.has(p.code)).map(p => p.name);
    const minus = g.permissions.filter(p => before.has(p.code) && !after.has(p.code)).map(p => p.name);
    if (plus.length) out.push(`${g.name}: thêm ${plus.join(', ')}`);
    if (minus.length) out.push(`${g.name}: bỏ ${minus.join(', ')}`);
  }
  return out;
}

/** Số mã đang tick trên tổng số mã của module, cho nhãn "12/22". */
export function moduleCount(perms: ReadonlySet<string>, m: PermModule): { on: number; total: number } {
  const codes = leavesOf(reportsOf(m));
  return { on: codes.filter(c => perms.has(c)).length, total: codes.length };
}
