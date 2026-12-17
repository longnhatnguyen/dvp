// Đường sparkline của ô KPI. Hàm thuần, không phụ thuộc Angular, để chạy spec bằng node:test.

export interface SparkPath {
  /** Lệnh path SVG; mỗi đoạn liền nhau bắt đầu bằng "M", tháng thiếu số làm đứt nét. */
  line: string;
  /** Chấm ở điểm cuối (đoạn dài 0, đầu tròn); null khi kỳ đang xem không có số. */
  dot: string | null;
  lastX: number;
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
  return { line, dot: lv == null ? null : `M${x(last).toFixed(1)},${y(lv).toFixed(1)}h0`, lastX: x(last) };
}
