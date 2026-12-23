// Bố cục "ô lớn + ô nhỏ" của Tổng quan (contract v1.30). Hàm thuần để chạy spec bằng node:test.

export interface LeadLayout {
  /** Số cột của vùng ô nhỏ, và số cột mỗi ô nhỏ chiếm (theo thứ tự ô), sao cho hai hàng đều kín. */
  units: number;
  spans: number[];
  /** Bề rộng cột ô lớn, tính theo `fr` của một cột nhỏ. */
  leadFr: number;
}

const gcd = (a: number, b: number): number => (b ? gcd(b, a % b) : a);

/** Ô đầu là sản lượng và có từ 3 ô thì ô đầu cao 2 hàng, phần còn lại chia 2 hàng; không thì null (lưới đều như cũ). */
export function leadLayout(codes: readonly string[]): LeadLayout | null {
  if ((codes[0] !== 'teu' && codes[0] !== 'roro_units') || codes.length < 3) return null;
  const rest = codes.length - 1;
  const top = Math.floor(rest / 2);
  const bottom = rest - top;
  const units = (top * bottom) / gcd(top, bottom);
  // Không hẹp hơn một ô ở hàng dưới; từ 6 ô trở lên giữ tỷ lệ 0,37 của bản đã duyệt.
  const leadFr = units * Math.max(0.37, 1 / bottom);
  return { units, leadFr, spans: Array.from({ length: rest }, (_, i) => units / (i < top ? top : bottom)) };
}
