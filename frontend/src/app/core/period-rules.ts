// Luật thuần của bộ chọn kỳ (contract v1.8 mục 15): kiểu kỳ, tham số gửi API, tuần ISO, danh sách kỳ, kiểu so sánh.
// Không phụ thuộc Angular để chạy spec bằng node:test.
import type { CompareMode, PeriodType } from './models';

/** Kiểu kỳ có trong menu nhưng chưa làm (contract 15.1): hiện "Đang phát triển", không bao giờ gửi lên API. */
export type DevPeriodType = 'realtime' | 'shift';

export const PERIOD_LABEL: Record<PeriodType, string> = {
  day: 'Ngày', week: 'Tuần', month: 'Tháng', quarter: 'Quý', year: 'Năm',
  mtd: 'Lũy kế tháng', qtd: 'Lũy kế quý', ytd: 'Lũy kế năm', custom: 'Tuỳ chọn',
};
export const DEV_PERIODS: readonly { id: DevPeriodType; label: string }[] = [
  { id: 'shift', label: 'Theo ca' },
  { id: 'realtime', label: 'Thời gian thực' },
];
/** Thứ tự trong menu khi meta chưa có `periodTypes`. */
export const ALL_PERIOD_TYPES: readonly PeriodType[] = ['day', 'week', 'month', 'quarter', 'year', 'mtd', 'qtd', 'ytd', 'custom'];

/** Kiểu kỳ chọn bằng một ngày: ngày và ba kiểu lũy kế (contract 15.1). */
export type DatedPeriodType = 'day' | CumulativePeriodType;
/** Kỳ lũy kế: từ đầu tháng/quý/năm của `date` tới `date`. */
export type CumulativePeriodType = 'mtd' | 'qtd' | 'ytd';

export function isDated(type: PeriodType): type is DatedPeriodType {
  return type === 'day' || isCumulative(type);
}
export function isCumulative(type: PeriodType): type is CumulativePeriodType {
  return type === 'mtd' || type === 'qtd' || type === 'ytd';
}

/** Kỳ chọn theo danh sách (năm + số thứ tự), theo ngày, hay theo khoảng. */
export type PeriodSel =
  | { type: 'month' | 'quarter' | 'year' | 'week'; year: number; index: number }
  | { type: DatedPeriodType; date: string }
  | { type: 'custom'; from: string; to: string };

export interface DataRange {
  dataStart: string;
  dataEnd: string;
}

export interface PeriodOption {
  /** Khoá trong ô chọn: "2026-11". */
  value: string;
  year: number;
  index: number;
  label: string;
  /** Nhãn ngắn cho màn hẹp. */
  short: string;
}

const DAY_RE = /^\d{4}-\d{2}-\d{2}$/;

function utc(day: string): Date {
  return new Date(`${day}T00:00:00Z`);
}
function iso(d: Date): string {
  return d.toISOString().slice(0, 10);
}
export function addDays(day: string, n: number): string {
  const d = utc(day);
  d.setUTCDate(d.getUTCDate() + n);
  return iso(d);
}
/** Ngày có thật dạng yyyy-MM-dd. */
export function isDay(s: string | null | undefined): s is string {
  if (!s || !DAY_RE.test(s)) return false;
  const d = utc(s);
  return !Number.isNaN(d.getTime()) && iso(d) === s;
}
/** "16/12/2026". */
export function dmy(day: string): string {
  return `${day.slice(8, 10)}/${day.slice(5, 7)}/${day.slice(0, 4)}`;
}
/** Số ngày của khoảng, tính cả hai đầu. */
export function spanDays(from: string, to: string): number {
  return Math.round((utc(to).getTime() - utc(from).getTime()) / 86_400_000) + 1;
}

/** Tuần ISO của một ngày: tuần bắt đầu thứ Hai, tuần 1 là tuần chứa thứ Năm đầu tiên của năm. */
export function isoWeekOf(day: string): { year: number; week: number } {
  const d = utc(day);
  const dow = (d.getUTCDay() + 6) % 7; // 0 = thứ Hai
  d.setUTCDate(d.getUTCDate() - dow + 3); // thứ Năm của tuần này quyết định năm ISO
  const year = d.getUTCFullYear();
  const firstThursday = new Date(Date.UTC(year, 0, 4));
  firstThursday.setUTCDate(firstThursday.getUTCDate() - ((firstThursday.getUTCDay() + 6) % 7) + 3);
  return { year, week: 1 + Math.round((d.getTime() - firstThursday.getTime()) / (7 * 86_400_000)) };
}

/** Thứ Hai của tuần ISO `week` năm ISO `year`. */
export function isoWeekMonday(year: number, week: number): string {
  const jan4 = new Date(Date.UTC(year, 0, 4));
  jan4.setUTCDate(jan4.getUTCDate() - ((jan4.getUTCDay() + 6) % 7) + (week - 1) * 7);
  return iso(jan4);
}

/** Năm ISO có 52 hay 53 tuần (28/12 luôn nằm trong tuần cuối). */
export function isoWeeksIn(year: number): number {
  return isoWeekOf(`${year}-12-28`).week;
}

/** "14–20/12/2026", "30/11–06/12/2026", "29/12/2025–04/01/2026". */
export function rangeLabel(from: string, to: string): string {
  if (from === to) return dmy(from);
  if (from.slice(0, 7) === to.slice(0, 7)) return `${from.slice(8, 10)}–${dmy(to)}`;
  if (from.slice(0, 4) === to.slice(0, 4)) return `${from.slice(8, 10)}/${from.slice(5, 7)}–${dmy(to)}`;
  return `${dmy(from)}–${dmy(to)}`;
}

export function isPeriodType(s: string | null | undefined): s is PeriodType {
  return !!s && (ALL_PERIOD_TYPES as readonly string[]).includes(s);
}

/** Kiểu so sánh được phép theo kiểu kỳ (contract 15.2): lũy kế năm không có "kỳ trước"; lũy kế tháng, quý có. */
export function compareModesFor(type: PeriodType, modes: readonly CompareMode[] = ['prev', 'yoy']): CompareMode[] {
  return modes.filter(m => !(type === 'ytd' && m === 'prev'));
}

/**
 * Ngày đầu của kỳ lũy kế (contract 15.1): ngày 01 tháng (`mtd`), ngày đầu quý (`qtd`), 01/01 (`ytd`) của `date`,
 * cắt ở `dataStart` như API.
 */
export function cumulativeStart(type: CumulativePeriodType, date: string, range?: DataRange): string {
  const y = date.slice(0, 4), m = +date.slice(5, 7);
  const month = type === 'mtd' ? m : type === 'qtd' ? m - ((m - 1) % 3) : 1;
  const start = `${y}-${String(month).padStart(2, '0')}-01`;
  return range && start < range.dataStart ? range.dataStart : start;
}

/** Kiểu so sánh gửi đi: lựa chọn trên URL nếu hợp lệ với kiểu kỳ, không thì cùng kỳ. */
export function effectiveCompare(type: PeriodType, requested: string | null | undefined): CompareMode {
  return requested === 'prev' && type !== 'ytd' ? 'prev' : 'yoy';
}

/** Cách gom số theo kiểu kỳ (contract 15.3), để ghi chú dưới bộ chọn. */
export function basisOf(type: PeriodType): 'recording' | 'workDate' {
  return type === 'day' || type === 'week' || type === 'custom' ? 'workDate' : 'recording';
}

/**
 * Các kỳ chọn theo danh sách (tháng, quý, năm, tuần) chạm khoảng có dữ liệu, mới nhất trước.
 * Kỳ chứa `dataEnd` ghi "(lũy kế)" khi chưa trọn.
 */
export function periodOptions(type: 'month' | 'quarter' | 'year' | 'week', range: DataRange): PeriodOption[] {
  const out: PeriodOption[] = [];
  const { dataStart: start, dataEnd: end } = range;
  if (type === 'week') {
    const last = isoWeekOf(end);
    const first = isoWeekOf(start);
    for (let y = last.year; y >= first.year; y--) {
      const hi = y === last.year ? last.week : isoWeeksIn(y);
      const lo = y === first.year ? first.week : 1;
      for (let w = hi; w >= lo; w--) {
        const mon = isoWeekMonday(y, w);
        const sun = addDays(mon, 6);
        const partial = sun > end;
        const span = partial ? `đến ${dmy(end).slice(0, 5)}` : rangeLabel(mon, sun).replace(/\/\d{4}$/, '');
        out.push({ value: `${y}-${w}`, year: y, index: w, label: `Tuần ${w}/${y} (${span})`, short: `Tuần ${w}/${String(y).slice(2)}` });
      }
    }
    return out;
  }
  const ey = +end.slice(0, 4), em = +end.slice(5, 7), ed = +end.slice(8, 10);
  const sy = +start.slice(0, 4), sm = +start.slice(5, 7);
  const monthEnds = new Date(Date.UTC(ey, em, 0)).getUTCDate() === ed;
  for (let y = ey; y >= sy; y--) {
    const lastIndex = type === 'year' ? 1 : type === 'quarter' ? (y === ey ? Math.ceil(em / 3) : 4) : y === ey ? em : 12;
    const firstIndex = y !== sy || type === 'year' ? 1 : type === 'quarter' ? Math.ceil(sm / 3) : sm;
    for (let i = lastIndex; i >= firstIndex; i--) {
      const current = y === ey && (type === 'year' || (type === 'quarter' ? i === Math.ceil(em / 3) : i === em));
      const full = type === 'year' ? em === 12 && monthEnds : type === 'quarter' ? em % 3 === 0 && monthEnds : monthEnds;
      const label = type === 'year' ? `Năm ${y}` : `${PERIOD_LABEL[type]} ${i}/${y}`;
      const short = type === 'year' ? String(y) : type === 'quarter' ? `Q${i}/${String(y).slice(2)}` : `${i}/${String(y).slice(2)}`;
      out.push({ value: `${y}-${i}`, year: y, index: i, label: current && !full ? `${label} (lũy kế)` : label, short });
    }
  }
  return out;
}

/** Ngày nằm trong khoảng dữ liệu. */
export function clampDay(day: string, range: DataRange): string {
  return day < range.dataStart ? range.dataStart : day > range.dataEnd ? range.dataEnd : day;
}

/** Khoảng tuỳ chọn mặc định: 30 ngày kết thúc ở ngày cuối có dữ liệu. */
export function defaultCustom(range: DataRange): { from: string; to: string } {
  return { from: clampDay(addDays(range.dataEnd, -29), range), to: range.dataEnd };
}

/** Đọc tham số kỳ trên URL. */
export interface PeriodQuery {
  get(key: string): string | null;
}

/**
 * Kỳ đang chọn từ URL. Kỳ theo danh sách lạ thì về kỳ mới nhất. Ngày sai định dạng thì về mặc định; ngày đúng định
 * dạng nhưng ngoài khoảng vẫn gửi đi, để API trả 400 theo trường và bộ chọn hiện lỗi cạnh ô.
 */
export function resolvePeriod(q: PeriodQuery, range: DataRange): PeriodSel {
  const raw = q.get('period');
  const type: PeriodType = isPeriodType(raw) ? raw : 'month';
  switch (type) {
    case 'day':
    case 'mtd':
    case 'qtd':
    case 'ytd': {
      const date = q.get('date');
      return { type, date: isDay(date) ? date : range.dataEnd };
    }
    case 'custom': {
      const from = q.get('from'), to = q.get('to');
      return isDay(from) && isDay(to) ? { type, from, to } : { type, ...defaultCustom(range) };
    }
    default: {
      const options = periodOptions(type, range);
      const year = Number(q.get('year'));
      const index = type === 'year' ? 1 : Number(q.get('index'));
      const hit = options.find(o => o.year === year && o.index === index) ?? options[0];
      return { type, year: hit?.year ?? +range.dataEnd.slice(0, 4), index: hit?.index ?? 1 };
    }
  }
}

/** Tham số của `GET /api/dashboard/{tab}` (contract 15). */
export function periodParams(sel: PeriodSel, compare: CompareMode): Record<string, string | number> {
  const base = { periodType: sel.type, compare: effectiveCompare(sel.type, compare) };
  switch (sel.type) {
    case 'day':
    case 'mtd':
    case 'qtd':
    case 'ytd':
      return { ...base, date: sel.date };
    case 'custom':
      return { ...base, from: sel.from, to: sel.to };
    default:
      return { ...base, year: sel.year, index: sel.index };
  }
}

/** Tham số URL của một kỳ (bỏ các khoá không dùng). */
export function periodUrl(sel: PeriodSel): Record<string, string | number | null> {
  const none = { year: null, index: null, date: null, from: null, to: null };
  switch (sel.type) {
    case 'day':
    case 'mtd':
    case 'qtd':
    case 'ytd':
      return { ...none, period: sel.type, date: sel.date };
    case 'custom':
      return { ...none, period: sel.type, from: sel.from, to: sel.to };
    default:
      return { ...none, period: sel.type, year: sel.year, index: sel.type === 'year' ? null : sel.index };
  }
}

/** Nhãn kỳ đang chọn (trước khi có response), cho dòng "Đang tải số liệu …". */
export function selectionLabel(sel: PeriodSel): string {
  switch (sel.type) {
    case 'day': return `ngày ${dmy(sel.date)}`;
    case 'mtd':
    case 'qtd':
    case 'ytd': return `${PERIOD_LABEL[sel.type].toLowerCase()} ${rangeLabel(cumulativeStart(sel.type, sel.date), sel.date)}`;
    case 'custom': return rangeLabel(sel.from, sel.to);
    case 'week': return `tuần ${sel.index}/${sel.year}`;
    case 'year': return `năm ${sel.year}`;
    default: return `${PERIOD_LABEL[sel.type].toLowerCase()} ${sel.index}/${sel.year}`;
  }
}

/**
 * Nhãn lớn và dòng phụ của một kỳ theo danh sách, cho bảng chọn kỳ trên điện thoại:
 * "Tháng 12/2026" + "lũy kế đến 17/12"; "Tuần 50/2026" + "07–13/12".
 */
export function optionHeadline(o: PeriodOption, dataEnd: string): { main: string; sub: string } {
  const m = /^(.*) \((.*)\)$/.exec(o.label);
  if (!m) return { main: o.label, sub: '' };
  const to = dmy(dataEnd).slice(0, 5);
  const sub = m[2] === 'lũy kế' ? `lũy kế đến ${to}` : m[2].startsWith('đến ') ? `lũy kế ${m[2]}` : m[2];
  return { main: m[1], sub };
}
