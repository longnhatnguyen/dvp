// Đường sparkline của ô KPI. Hàm thuần, không phụ thuộc Angular, để chạy spec bằng node:test.

export interface SparkPath {
  /** Lệnh path SVG; mỗi đoạn liền nhau bắt đầu bằng "M", tháng thiếu số làm đứt nét. */
  line: string;
  /** Chấm ở điểm cuối (đoạn dài 0, đầu tròn); null khi kỳ đang xem không có số. */
  dot: string | null;
  lastX: number;
  /** Toạ độ từng tháng (null khi tháng không có số), để di chấm theo chuột. */
  pts: ({ x: number; y: number } | null)[];
}

/**
 * Toạ độ trong khung w × h. Tháng `null` là không có số: đường đứt ở đó, không nối hai bên và không hạ về 0.
 * Ít hơn 2 điểm có số thì không vẽ.
 */
export function sparkPath(data: readonly (number | null)[], w: number, h: number, pad: number): SparkPath | null {
  const values = data.filter((v): v is number => v != null);
  if (values.length < 2) return null;
  const min = Math.min(...values);
  const span = Math.max(...values) - min || 1;
  const x = (i: number) => (data.length === 1 ? 0 : (i / (data.length - 1)) * w);
  const y = (v: number) => h - pad - ((v - min) / span) * (h - pad * 2);
  let line = '';
  let prevNull = true;
  data.forEach((v, i) => {
    if (v == null) { prevNull = true; return; }
    line += `${prevNull ? 'M' : 'L'}${x(i).toFixed(1)},${y(v).toFixed(1)}`;
    prevNull = false;
  });
  const last = data.length - 1;
  const lv = data[last];
  const pts = data.map((v, i) => (v == null ? null : { x: x(i), y: y(v) }));
  return { line, dot: lv == null ? null : dotAt(x(last), y(lv)), lastX: x(last), pts };
}

/** Chấm tròn tại (x, y): đoạn dài 0, đầu tròn. */
export function dotAt(x: number, y: number): string {
  return `M${x.toFixed(1)},${y.toFixed(1)}h0`;
}

/** Tháng có số gần vị trí chuột nhất; `frac` là vị trí ngang 0–1 trong khung. Không tháng nào có số thì null. */
export function nearestIndex(data: readonly (number | null)[], frac: number): number | null {
  if (!data.length) return null;
  const target = Math.min(1, Math.max(0, frac)) * (data.length - 1);
  let best: number | null = null;
  data.forEach((v, i) => {
    if (v != null && (best == null || Math.abs(i - target) < Math.abs(best - target))) best = i;
  });
  return best;
}
