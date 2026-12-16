// Ngày giờ của nhật ký theo giờ Việt Nam (contract mục 7: from/to là yyyy-MM-dd giờ VN, lấy cả hai đầu).

const TZ = 'Asia/Ho_Chi_Minh';
const dayFmt = new Intl.DateTimeFormat('en-CA', { timeZone: TZ, year: 'numeric', month: '2-digit', day: '2-digit' });
const timeFmt = new Intl.DateTimeFormat('en-GB', { timeZone: TZ, hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false });
const weekdayFmt = new Intl.DateTimeFormat('vi-VN', { timeZone: 'UTC', weekday: 'long' });

export type RangePreset = 'today' | '7d' | '30d';
export const PRESET_DAYS: Record<RangePreset, number> = { today: 1, '7d': 7, '30d': 30 };
export const DATE_RE = /^\d{4}-\d{2}-\d{2}$/;

/** "2026-12-16" theo giờ Việt Nam. */
export function vnDay(d: Date = new Date()): string {
  return dayFmt.format(d);
}

export function vnTime(iso: string): string {
  return timeFmt.format(new Date(iso));
}

export function addDays(day: string, n: number): string {
  const [y, m, d] = day.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d + n)).toISOString().slice(0, 10);
}

/** Số ngày của khoảng, tính cả hai đầu. */
export function spanDays(from: string, to: string): number {
  const ms = Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`);
  return Math.round(ms / 86_400_000) + 1;
}

/** "Hôm nay · 16/12/2026", "Hôm qua · 15/12/2026", "Thứ hai · 14/12/2026". */
export function dayHeading(day: string, today: string): string {
  const [y, m, d] = day.split('-');
  const date = `${d}/${m}/${y}`;
  if (day === today) return `Hôm nay · ${date}`;
  if (day === addDays(today, -1)) return `Hôm qua · ${date}`;
  const wd = weekdayFmt.format(new Date(`${day}T00:00:00Z`));
  return `${wd.charAt(0).toUpperCase()}${wd.slice(1)} · ${date}`;
}

export function displayDay(day: string): string {
  const [y, m, d] = day.split('-');
  return `${d}/${m}/${y}`;
}
