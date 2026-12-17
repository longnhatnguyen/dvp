// Luật thuần của thanh phân trang (contract v1.6 mục 14). Không phụ thuộc Angular.

/** Số dòng/trang cho chọn; server nhận tối đa 100. */
export const PAGE_SIZES = [20, 50, 100] as const;
export const MAX_PAGE_SIZE = 100;
/** Số dòng mặc định của mọi bảng phân trang. */
export const DEFAULT_PAGE_SIZE = 20;

export type PageItem = number | 'gap';

/**
 * Các nút số trang, rút gọn bằng "…": luôn có trang đầu, trang cuối, trang đang xem và 1 trang hai bên.
 * Khoảng trống chỉ 1 trang thì hiện luôn trang đó thay cho "…" (vì "…" cũng chiếm một ô).
 */
export function pageItems(current: number, pages: number): PageItem[] {
  if (pages <= 0) return [];
  // Tới 7 trang thì hiện đủ: rút gọn bằng "…" không tiết kiệm được ô nào.
  if (pages <= 7) return Array.from({ length: pages }, (_, i) => i + 1);
  const c = Math.min(Math.max(1, current), pages);
  const keep = new Set([1, pages, c - 1, c, c + 1].filter(p => p >= 1 && p <= pages));
  // Ngay sát đầu/cuối thì giữ thêm cho đủ 5 nút, để thanh không co giãn khi chuyển trang.
  if (c <= 3) [2, 3, 4].forEach(p => p <= pages && keep.add(p));
  if (c >= pages - 2) [pages - 1, pages - 2, pages - 3].forEach(p => p >= 1 && keep.add(p));
  const sorted = [...keep].sort((a, b) => a - b);
  const out: PageItem[] = [];
  sorted.forEach((p, i) => {
    const prev = sorted[i - 1];
    if (prev !== undefined && p - prev === 2) out.push(prev + 1);
    else if (prev !== undefined && p - prev > 2) out.push('gap');
    out.push(p);
  });
  return out;
}

/** "1–32 trên 32". Trang vượt quá số trang (server trả items rỗng) thì first > total: báo rõ. */
export function rangeText(page: number, pageSize: number, total: number): string {
  if (total <= 0) return '0 trên 0';
  const first = (page - 1) * pageSize + 1;
  if (first > total) return `Trang ${page} không có dòng nào (tổng ${total.toLocaleString('vi-VN')})`;
  const last = Math.min(total, page * pageSize);
  const n = (v: number) => v.toLocaleString('vi-VN');
  return `${n(first)}–${n(last)} trên ${n(total)}`;
}

export function pageCount(total: number, pageSize: number): number {
  return Math.max(1, Math.ceil(total / pageSize));
}

/** Đọc page/pageSize từ URL: sai thì về mặc định, pageSize chỉ nhận giá trị trong PAGE_SIZES. */
export function parsePaging(page: string | null, size: string | null, defaultSize: number): { page: number; pageSize: number } {
  const p = Math.floor(Number(page));
  const s = Number(size);
  return {
    page: Number.isFinite(p) && p >= 1 ? p : 1,
    pageSize: (PAGE_SIZES as readonly number[]).includes(s) ? s : defaultSize,
  };
}
