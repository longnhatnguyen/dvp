// Màu và độ đậm của huy hiệu so cùng kỳ ở ô KPI. Hàm thuần để chạy spec bằng node:test.
import type { Direction } from '../core/models';

/** good/bad theo chiều tốt của KPI; rise/fall cho KPI trung tính (chỉ báo chiều, không khen chê). */
export type TrendTone = 'good' | 'bad' | 'rise' | 'fall';

/** Ngưỡng độ lớn (% tương đối, hoặc điểm % với KPI dạng %): dưới 3 → bậc 1, dưới 10 → 2, dưới 25 → 3, còn lại → 4. */
const STEPS = [3, 10, 25];

export function trendTone(direction: Direction, up: boolean): TrendTone {
  if (direction === 'Neutral') return up ? 'rise' : 'fall';
  return up === (direction === 'HigherBetter') ? 'good' : 'bad';
}

/**
 * Bậc đậm 1–4 theo độ lớn chênh lệch. KPI dạng % dùng chênh điểm %; còn lại dùng % tương đối trên mốc.
 * Mốc bằng 0 hoặc âm thì không tính được tỷ lệ: trả bậc 1.
 */
export function trendLevel(value: number, previous: number, isPercent: boolean): 1 | 2 | 3 | 4 {
  const size = isPercent ? Math.abs(value - previous) : previous > 0 ? Math.abs(value / previous - 1) * 100 : 0;
  const i = STEPS.findIndex(s => size < s);
  return (i === -1 ? 4 : i + 1) as 1 | 2 | 3 | 4;
}
