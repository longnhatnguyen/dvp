// Luật thuần của bộ lọc đã lưu và báo cáo yêu thích (contract v1.15 mục 17). Không phụ thuộc Angular để chạy spec
// bằng node:test.
import type { Problem } from './auth-rules';
import type { CompareMode, PeriodType, TabId } from './models';
import { PERIOD_LABEL, PeriodSel, effectiveCompare, isDay, periodUrl, selectionLabel } from './period-rules';

export const FILTER_LIMIT = 20;
export const FILTER_NAME_MAX = 60;
export const FAVORITE_LIMIT = 50;

/** `SavedFilterRequest` (contract 17.1). */
export interface SavedFilterRequest {
  name: string;
  periodType: PeriodType;
  compare: CompareMode;
  latest: boolean;
  year: number | null;
  index: number | null;
  date: string | null;
  from: string | null;
  to: string | null;
}

export interface SavedFilter extends SavedFilterRequest {
  id: number;
  createdAt: string;
}

/** Kiểu kỳ được "Luôn lấy kỳ mới nhất" (contract 17.1): mọi kiểu trừ khoảng tuỳ chọn. */
const LATEST_TYPES: readonly PeriodType[] = ['month', 'quarter', 'year', 'week', 'day', 'mtd', 'qtd', 'ytd'];

export function canLatest(type: PeriodType): boolean {
  return LATEST_TYPES.includes(type);
}

/** Request lưu bộ lọc từ kỳ đang chọn. `latest` chỉ giữ khi kiểu cho phép; khi đó mọi tham số kỳ là null. */
export function filterRequest(name: string, sel: PeriodSel, compare: CompareMode, latest: boolean): SavedFilterRequest {
  const base: SavedFilterRequest = {
    name: name.trim(), periodType: sel.type, compare: effectiveCompare(sel.type, compare), latest: latest && canLatest(sel.type),
    year: null, index: null, date: null, from: null, to: null,
  };
  if (base.latest) return base;
  if ('index' in sel) return { ...base, year: sel.year, index: sel.type === 'year' ? null : sel.index };
  if ('date' in sel) return { ...base, date: sel.date };
  return { ...base, from: sel.from, to: sel.to };
}

/** Kỳ cố định của bộ lọc; null khi là "mới nhất" hoặc thiếu tham số. */
export function filterSelection(f: SavedFilterRequest): PeriodSel | null {
  if (f.latest) return null;
  switch (f.periodType) {
    case 'day':
    case 'mtd':
    case 'qtd':
    case 'ytd':
      return isDay(f.date) ? { type: f.periodType, date: f.date } : null;
    case 'custom':
      return isDay(f.from) && isDay(f.to) ? { type: 'custom', from: f.from, to: f.to } : null;
    case 'year':
      return f.year ? { type: 'year', year: f.year, index: 1 } : null;
    default:
      return f.year && f.index ? { type: f.periodType, year: f.year, index: f.index } : null;
  }
}

/**
 * Query URL để áp bộ lọc (thay các khoá kỳ, giữ các khoá khác). "Mới nhất": chỉ có `period`, không tham số kỳ, để
 * bộ chọn kỳ lấy kỳ mặc định chứa `dataEnd` lúc áp (như khi đổi kiểu kỳ trên thanh lọc).
 */
export function filterQuery(f: SavedFilterRequest): Record<string, string | number | null> {
  const sel = filterSelection(f);
  const period = sel ? periodUrl(sel) : { year: null, index: null, date: null, from: null, to: null, period: f.periodType };
  return { ...period, compare: effectiveCompare(f.periodType, f.compare) === 'prev' ? 'prev' : null };
}

/** Dòng mô tả dưới tên bộ lọc: "Tháng mới nhất · so cùng kỳ", "Tháng 11/2026 · so kỳ trước". */
export function filterSummary(f: SavedFilterRequest): string {
  const sel = filterSelection(f);
  let period: string;
  if (sel) {
    const s = selectionLabel(sel);
    period = s.charAt(0).toUpperCase() + s.slice(1);
  } else {
    period = `${PERIOD_LABEL[f.periodType]} mới nhất`;
  }
  return `${period} · so ${effectiveCompare(f.periodType, f.compare) === 'prev' ? 'kỳ trước' : 'cùng kỳ'}`;
}

/** Khoá so trùng tên, như máy chủ: bỏ khoảng trắng hai đầu, chuẩn hoá NFC, chữ hoa. */
function nameKey(name: string): string {
  return name.trim().normalize('NFC').toUpperCase();
}

/** Kiểm tên trước khi gửi (máy chủ kiểm lại): rỗng, quá dài, trùng tên khác hoa thường trong cùng tài khoản. */
export function filterNameError(name: string, existing: readonly Pick<SavedFilter, 'id' | 'name'>[], exceptId?: number): string | null {
  const t = name.trim();
  if (!t) return 'Nhập tên bộ lọc.';
  if (t.length > FILTER_NAME_MAX) return `Tên tối đa ${FILTER_NAME_MAX} ký tự.`;
  if (existing.some(f => f.id !== exceptId && nameKey(f.name) === nameKey(t))) return 'Đã có bộ lọc trùng tên này.';
  return null;
}

/** Lỗi của API bộ lọc: lỗi gắn với ô tên (`field: 'name'`) hay lỗi chung. */
export function filterProblem(p: Problem): { field: 'name' | null; text: string } {
  // Xét mã trước mã trạng thái: `xsrf_invalid` cũng là 400.
  if (p.code === 'xsrf_invalid') return { field: null, text: 'Phiên làm việc vừa thay đổi. Tải lại trang rồi làm lại.' };
  if (p.code === 'filter_name_taken') return { field: 'name', text: 'Đã có bộ lọc trùng tên này.' };
  if (p.code === 'filter_limit') return { field: null, text: `Đã có ${FILTER_LIMIT} bộ lọc. Xoá bớt rồi lưu lại.` };
  if (p.status === 404) return { field: null, text: 'Bộ lọc này không còn, có thể đã bị xoá ở cửa sổ khác.' };
  if (p.status === 400) {
    const name = p.errors['name']?.[0];
    if (name) return { field: 'name', text: name };
    const first = Object.values(p.errors)[0]?.[0];
    return { field: null, text: first ?? p.title ?? 'Bộ lọc chưa hợp lệ.' };
  }
  if (p.status === 0) return { field: null, text: 'Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại.' };
  if (p.status >= 500) return { field: null, text: 'Máy chủ đang gặp sự cố. Thử lại sau ít phút.' };
  return { field: null, text: p.title ?? 'Không lưu được bộ lọc.' };
}

/** Sắp như `GET /api/me/filters`: theo tên, không phân biệt hoa thường, văn hoá vi-VN. */
export function sortFilters<T extends Pick<SavedFilter, 'name'>>(list: readonly T[]): T[] {
  return [...list].sort((a, b) => a.name.localeCompare(b.name, 'vi', { sensitivity: 'base' }));
}

// ----- Yêu thích (17.2, 17.3) -----

const PREFIX_TAB: Record<string, TabId> = { ov: 'overview', tp: 'throughput', op: 'operations', rr: 'roro', fn: 'finance', wf: 'workforce' };

/**
 * Tab chứa báo cáo: `ov_*` ở Tổng quan, còn lại theo màn gốc trong cây quyền (tiền tố `tp_`, `op_`, `rr_`, `fn_`, `wf_`).
 * `*_summary` là nhóm chỉ tiêu, không phải thẻ báo cáo: null.
 */
export function tabOfReport(id: string): TabId | null {
  // v1.19 mục 20.4: `opc_now_*`, `opc_pd_*`, `opr_now_*`, `opr_pd_*` về màn Hiện tại / Định kỳ của module.
  const ops = /^(opc|opr)_(now|pd)_[a-z0-9_]+$/.exec(id);
  if (ops) return id.endsWith('_summary') ? null : (`${ops[1]}_${ops[2] === 'now' ? 'now' : 'period'}` as TabId);
  const m = /^([a-z]{2})_[a-z0-9_]+$/.exec(id);
  if (!m || id.endsWith('_summary')) return null;
  return PREFIX_TAB[m[1]] ?? null;
}

/** Các tab cần gọi dashboard cho danh sách yêu thích, theo thứ tự xuất hiện; chỉ tab được mở (`allowed`). */
export function favoriteTabs(ids: readonly string[], allowed: readonly TabId[]): TabId[] {
  const out: TabId[] = [];
  for (const id of ids) {
    const tab = tabOfReport(id);
    if (tab && allowed.includes(tab) && !out.includes(tab)) out.push(tab);
  }
  return out;
}

/**
 * Báo cáo yêu thích theo đúng thứ tự đã xếp, lấy từ dashboard của từng tab. Báo cáo không có trong response (mất
 * quyền, tab chưa tải hoặc lỗi) thì bỏ qua.
 */
export function pickFavorites<D extends { reports: readonly { id: string }[] }>(
  ids: readonly string[],
  byTab: Partial<Record<TabId, D | undefined>>,
): { id: string; tab: TabId; report: D['reports'][number]; dash: D }[] {
  const out: { id: string; tab: TabId; report: D['reports'][number]; dash: D }[] = [];
  for (const id of ids) {
    const tab = tabOfReport(id);
    const dash = tab ? byTab[tab] : undefined;
    const report = dash?.reports.find(r => r.id === id);
    if (tab && dash && report) out.push({ id, tab, report, dash });
  }
  return out;
}

/**
 * Danh sách làm gốc cho một lần ghi yêu thích: chỉ khi đã đồng bộ với máy chủ (GET đã về, không đang tải lại, không
 * lỗi). Chưa có thì không được ghi: PUT là ghi thay cả danh sách, ghi từ danh sách rỗng sẽ xoá sạch của người dùng.
 */
export function writableFavorites(s: { loaded: boolean; loading: boolean; ids: readonly string[] }): readonly string[] | null {
  return s.loaded && !s.loading ? s.ids : null;
}

/** Bật/tắt một báo cáo: thêm vào cuối, hoặc bỏ ra. Đủ `FAVORITE_LIMIT` thì không thêm (trả null). */
export function toggleFavorite(ids: readonly string[], id: string): string[] | null {
  if (ids.includes(id)) return ids.filter(x => x !== id);
  return ids.length >= FAVORITE_LIMIT ? null : [...ids, id];
}

/**
 * Đổi chỗ báo cáo `id` với báo cáo đang hiện liền trên (`delta = -1`) hoặc liền dưới (`+1`) trên màn Yêu thích.
 * `visible` là các id đang hiện; id ẩn (mất quyền) giữ nguyên chỗ trong danh sách. Không đổi được thì trả null.
 */
export function moveFavorite(ids: readonly string[], visible: readonly string[], id: string, delta: -1 | 1): string[] | null {
  const at = visible.indexOf(id);
  const other = visible[at + delta];
  if (at < 0 || other === undefined) return null;
  const out = [...ids];
  const i = out.indexOf(id), j = out.indexOf(other);
  if (i < 0 || j < 0) return null;
  [out[i], out[j]] = [out[j], out[i]];
  return out;
}
