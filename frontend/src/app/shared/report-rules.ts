// Luật thuần của thẻ báo cáo: gộp Top N + "Khác", tháng không có số liệu. Không phụ thuộc Angular.
import type { Report, Series } from '../core/models';

/** Số hãng hiện ở thẻ gọn (mẫu mix-and-operators.png); bản phóng to hiện đủ. */
export const TOP_N = 5;

/** Tồn bãi theo loại hàng: mỗi mã CARGO_TYPE là một loại, thẻ gọn cũng hiện đủ, không gộp "Khác" (contract v1.29). */
export const CARGO_TYPE_REPORT_ID = 'opc_now_stock_type';

/** Số mục thẻ gọn được hiện trước khi gộp "Khác". */
export function topNOf(r: Pick<Report, 'id'>): number {
  return r.id === CARGO_TYPE_REPORT_ID ? Infinity : TOP_N;
}

export interface RankedRow {
  name: string;
  value: number;
  /** Tỷ trọng trên tổng, 0–100. */
  share: number;
}

export interface Ranked {
  rows: RankedRow[];
  /** Phần còn lại gộp thành một dòng; null khi không có gì để gộp. */
  other: (RankedRow & { count: number }) | null;
  total: number;
  /** Số mục có số (không tính mục null). */
  count: number;
}

/**
 * Xếp hạng giảm dần, giữ `n` mục đầu, gộp phần còn lại vào "Khác (N)". `n = Infinity` để lấy đủ (bản phóng to).
 * Mục null (không có số) bị bỏ, không tính như 0. Chỉ còn đúng 1 mục ngoài top thì hiện luôn mục đó, không gộp.
 */
export function rankWithOther(categories: readonly string[], values: readonly (number | null)[], n: number): Ranked {
  const items = categories
    .map((name, i) => ({ name, value: values[i] }))
    .filter((x): x is { name: string; value: number } => x.value != null)
    .sort((a, b) => b.value - a.value);
  const total = items.reduce((s, x) => s + x.value, 0);
  const share = (v: number) => (total ? (v / total) * 100 : 0);
  const keep = items.length - n <= 1 ? items.length : n;
  const rows = items.slice(0, keep).map(x => ({ ...x, share: share(x.value) }));
  const rest = items.slice(keep);
  const otherValue = rest.reduce((s, x) => s + x.value, 0);
  return {
    rows,
    other: rest.length ? { name: `Khác (${rest.length})`, value: otherValue, share: share(otherValue), count: rest.length } : null,
    total,
    count: items.length,
  };
}

/**
 * Thẻ xếp hạng (hãng khai thác): thanh ngang không có ngưỡng và nhiều hơn TOP_N mục. Thẻ `donut` (v1.19, tỷ trọng
 * theo hãng) nhiều mục cũng vẽ bằng thanh xếp hạng kèm tỷ trọng; tối đa [DONUT_MAX] mục thì vẽ vành khuyên (v1.30).
 */
export const DONUT_MAX = 4;

export function isRanked(r: Report): boolean {
  return (r.kind === 'donut' && r.categories.length > DONUT_MAX) || (r.kind === 'hbar' && !(r.thresholds?.length) && r.categories.length > TOP_N);
}

/**
 * Ô không có số liệu của biểu đồ theo thời gian (tháng hoặc ngày): số thực hiện là null (stacked: mọi phần null) nằm
 * trước ô cuối có số. Các ô null ở cuối là ô chưa tới (sau `dataEnd`), không tính. API trả null khi chưa đồng bộ phủ (contract mục 8).
 */
export function missingIndices(r: Report): number[] {
  if (r.kind !== 'bar-vs-line' && r.kind !== 'line' && r.kind !== 'stacked-bar' && r.kind !== 'plan-vs-actual') return [];
  const shown = r.series.filter(s => (r.kind === 'stacked-bar' ? s.role === 'part' : s.role === 'actual'));
  if (shown.length === 0) return [];
  const empty = r.categories.map((_, i) => shown.every(s => s.data[i] == null));
  const last = empty.lastIndexOf(false);
  return empty.flatMap((e, i) => (e && i < last ? [i] : []));
}

/**
 * Đơn vị của trục thời gian (contract v1.7 mục 15.4): ô "dd/MM" là ngày; "T1"…"T12", "T1/26" là tháng.
 * Dùng cho chữ "Không có số liệu ngày/tháng này" và tiêu đề cột đầu của bảng.
 */
export function axisUnit(r: Pick<Report, 'categories'>): 'ngày' | 'tháng' {
  return r.categories.length > 0 && /^\d{2}\/\d{2}$/.test(r.categories[0]) ? 'ngày' : 'tháng';
}

/** Chuỗi thực hiện và chuỗi so sánh của biểu đồ cột-đường, theo `role` (không theo vị trí). */
export function barLineSeries(r: Report): { actual: Series; comparison: Series | undefined } {
  const actual = r.series.find(s => s.role === 'actual') ?? r.series[0];
  return { actual, comparison: r.series.find(s => s.role === 'compare') ?? r.series.find(s => s !== actual) };
}

/** Gộp các chỉ số liền nhau thành dải [đầu, cuối]. */
export function runs(indices: readonly number[]): [number, number][] {
  const out: [number, number][] = [];
  for (const i of indices) {
    const last = out[out.length - 1];
    if (last && last[1] === i - 1) last[1] = i;
    else out.push([i, i]);
  }
  return out;
}

/** "T6–T7" hoặc "T3, T6–T7" để ghi dưới biểu đồ. */
export function missingLabel(r: Report): string | null {
  const idx = missingIndices(r);
  if (idx.length === 0) return null;
  return runs(idx).map(([a, b]) => (a === b ? r.categories[a] : `${r.categories[a]}–${r.categories[b]}`)).join(', ');
}

/**
 * Bản gọn của thẻ xếp hạng để dựng bảng trong thẻ: giữ đúng các mục của Top N (cùng luật với `rankWithOther`)
 * và gộp phần còn lại thành "Khác (N)" bằng cách cộng từng series. Chỉ đúng khi mọi series cộng dồn được
 * (sản lượng, tỷ trọng, lượt tàu); thẻ xếp hạng hiện chỉ có các series như vậy. Không có gì để gộp thì trả nguyên.
 */
export function collapseRanked(r: Report, n: number): Report {
  const actual = r.series.find(s => s.role === 'actual')?.data ?? [];
  const ranked = rankWithOther(r.categories, actual, n);
  if (!ranked.other) return r;
  const keep = ranked.rows.map(x => r.categories.indexOf(x.name));
  const rest = r.categories.map((_, i) => i).filter(i => actual[i] != null && !keep.includes(i));
  const add = (data: readonly (number | null)[]) =>
    rest.some(i => data[i] != null) ? rest.reduce((t, i) => t + (data[i] ?? 0), 0) : null;
  return {
    ...r,
    categories: [...keep.map(i => r.categories[i]), ranked.other.name],
    series: r.series.map(s => ({ ...s, data: [...keep.map(i => s.data[i]), add(s.data)] })),
  };
}

/** Giá trị của thẻ `gauge` (series `actual`, 1 số, %) và các dòng số đi kèm (series `table`). */
export interface MeterView {
  value: number | null;
  /** Bề rộng thanh, 0–100. */
  width: number;
  /** Vượt 100% (dữ liệu chưa sạch hoặc sức chứa nhập thiếu): thanh đầy, ghi rõ. */
  over: boolean;
  rows: { name: string; value: number | null; unit: string; decimals: number }[];
}

export function meterView(r: Pick<Report, 'series' | 'unit' | 'decimals'>): MeterView {
  const value = r.series.find(s => s.role === 'actual')?.data[0] ?? null;
  const rows = r.series
    .filter(s => s.role === 'table')
    .map(s => ({ name: s.name, value: s.data[0] ?? null, unit: s.unit ?? '', decimals: s.decimals ?? 0 }));
  return { value, width: value == null ? 0 : Math.max(0, Math.min(100, value)), over: value != null && value > 100, rows };
}

