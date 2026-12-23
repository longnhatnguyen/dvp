// Màu của số chênh so cùng kỳ ở ô KPI. Hàm thuần để chạy spec bằng node:test.
import type { Direction } from '../core/models';

/** good/bad theo chiều tốt của KPI; rise/fall cho KPI trung tính (chỉ báo chiều, không khen chê). */
export type TrendTone = 'good' | 'bad' | 'rise' | 'fall';

export function trendTone(direction: Direction, up: boolean): TrendTone {
  if (direction === 'Neutral') return up ? 'rise' : 'fall';
  return up === (direction === 'HigherBetter') ? 'good' : 'bad';
}
