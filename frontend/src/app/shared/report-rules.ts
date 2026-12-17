// Luật thuần của thẻ báo cáo: gộp Top N + "Khác", tháng không có số liệu. Không phụ thuộc Angular.
import type { Report } from '../core/models';

/** Số hãng hiện ở thẻ gọn (mẫu mix-and-operators.png); bản phóng to hiện đủ. */
export const TOP_N = 5;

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

/** Thẻ xếp hạng (hãng khai thác): thanh ngang không có ngưỡng và nhiều hơn TOP_N mục. */
export function isRanked(r: Report): boolean {
  return r.kind === 'hbar' && !(r.thresholds?.length) && r.categories.length > TOP_N;
}

/**
 * Tháng không có số liệu của biểu đồ theo tháng: số thực hiện là null (stacked: mọi phần null) nằm trước tháng cuối
 * có số. Các tháng null ở cuối là tháng chưa tới, không tính. API trả null khi chưa đồng bộ phủ (contract mục 8).
 */
export function missingIndices(r: Report): number[] {
  if (r.kind !== 'bar-vs-line' && r.kind !== 'line' && r.kind !== 'stacked-bar') return [];
  const shown = r.series.filter(s => (r.kind === 'stacked-bar' ? s.role === 'part' : s.role === 'actual'));
  if (shown.length === 0) return [];
  const empty = r.categories.map((_, i) => shown.every(s => s.data[i] == null));
  const last = empty.lastIndexOf(false);
  return empty.flatMap((e, i) => (e && i < last ? [i] : []));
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
