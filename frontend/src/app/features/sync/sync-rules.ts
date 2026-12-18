// Luật thuần của đồng bộ TOS và kỳ ghi nhận chuyến tàu (contract v1.4 mục 12). Không phụ thuộc Angular.
import { type Problem, requestError } from '../../core/auth-rules';

export type SyncStatus = 'running' | 'succeeded' | 'failed';

/** SyncRunDto, contract mục 12.1. */
export interface SyncRun {
  id: number;
  startedAt: string;
  finishedAt: string | null;
  from: string;
  to: string;
  status: SyncStatus;
  requestedBy: string;
  containerRows: number;
  roroRows: number;
  vesselRows: number;
  /** v1.6: số ngày có số cổng, lưu bãi, doanh thu; số tháng có số chấm công. Thiếu (bản ghi cũ) coi như null. */
  gateRows?: number | null;
  dwellRows?: number | null;
  revenueRows?: number | null;
  staffRows?: number | null;
  error: string | null;
}

/** Contract v1.6 mục 12.1 và 14: lịch sử đồng bộ phân trang. */
export interface SyncStatusDto {
  lastSuccessAt: string | null;
  items: SyncRun[];
  total: number;
  page: number;
  pageSize: number;
}

/** Contract v1.6 mục 12.1 và 14: danh sách chuyến phân trang. */
export interface VesselPage {
  items: VesselVisit[];
  total: number;
  page: number;
  pageSize: number;
}

export type VesselSort = 'atd' | 'shipKey' | 'operator' | 'period';
export const VESSEL_SORTS: readonly VesselSort[] = ['atd', 'shipKey', 'operator', 'period'];
export type SortDir = 'asc' | 'desc';
export interface VesselOrder { sort: VesselSort; dir: SortDir }
/** Contract mục 12.1: mặc định `atd` tăng dần. */
export const DEFAULT_VESSEL_ORDER: VesselOrder = { sort: 'atd', dir: 'asc' };

/** Đọc `sort`/`dir` trên URL; giá trị lạ thì về mặc định để không gửi tham số server trả 400. */
export function parseVesselOrder(sort: string | null, dir: string | null): VesselOrder {
  const s = (VESSEL_SORTS as readonly string[]).includes(sort ?? '') ? (sort as VesselSort) : DEFAULT_VESSEL_ORDER.sort;
  return { sort: s, dir: dir === 'desc' ? 'desc' : 'asc' };
}

/** Bấm tiêu đề cột: cột đang sắp thì đảo chiều, cột khác thì sắp tăng dần. */
export function toggleVesselOrder(current: VesselOrder, col: VesselSort): VesselOrder {
  return current.sort === col ? { sort: col, dir: current.dir === 'asc' ? 'desc' : 'asc' } : { sort: col, dir: 'asc' };
}

/** VesselVisitDto, contract mục 12.3. Giờ là UTC, kỳ dạng yyyy-MM. */
export interface VesselVisit {
  shipKey: string;
  shipId: string | null;
  voyage: string | null;
  operator: string | null;
  berth: string | null;
  ata: string | null;
  berthDate: string | null;
  atd: string | null;
  lastWorkAt: string | null;
  defaultPeriod: string;
  period: string;
  isManual: boolean;
  manualReason: string | null;
  manualBy: string | null;
  manualAt: string | null;
  /**
   * Contract v1.9 mục 12.3: hai nhóm null độc lập. `teu`, `boxes` null khi không xem được màn Sản lượng;
   * `roroUnits`, `roroTonnes` null khi không xem được màn RoRo. Null hiện "—", không phải 0 (`vesselNumber`).
   */
  teu: number | null;
  boxes: number | null;
  roroUnits: number | null;
  roroTonnes: number | null;
}

/** Một số của chuyến: null (nhóm số không được xem) là "—", không phải 0. Mỗi ô tự xét, nên hai nhóm độc lập. */
export function vesselNumber(v: number | null | undefined, decimals = 0): string {
  return v == null ? '—' : v.toLocaleString('vi-VN', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
}

// ----- Khoảng ngày đồng bộ (12.1) -----
/** Contract v1.6: lần đồng bộ đầu lấy từ 01/12/2024 (tháng 1/2025 cần cả tháng liền trước). */
export const FIRST_SYNC_FROM = '2024-12-01';
/** Contract v1.14: không đồng bộ ngày trước 01/12/2024. */
export const EARLIEST_SYNC_DAY = '2024-12-01';
export const MAX_SYNC_DAYS = 1096;
const DAY_RE = /^\d{4}-\d{2}-\d{2}$/;

function isDay(s: string): boolean {
  if (!DAY_RE.test(s)) return false;
  const d = new Date(`${s}T00:00:00Z`);
  return !Number.isNaN(d.getTime()) && d.toISOString().slice(0, 10) === s;
}

export function displayDay(day: string): string {
  const [y, m, d] = day.split('-');
  return `${d}/${m}/${y}`;
}

function spanDays(from: string, to: string): number {
  return Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000) + 1;
}

export type RangeErrors = Partial<Record<'from' | 'to', string>>;

/**
 * Kiểm trước khi gửi, cùng thứ tự với server (contract 12.1). Ô trống là hợp lệ: server tự chọn.
 * Thiếu `from` thì không kiểm được độ dài khoảng (server mới biết ngày mặc định), để server báo.
 */
export function validateSyncRange(from: string, to: string, today: string): RangeErrors {
  const e: RangeErrors = {};
  if (from && !isDay(from)) e.from = 'Ngày bắt đầu không hợp lệ.';
  if (to && !isDay(to)) e.to = 'Ngày kết thúc không hợp lệ.';
  if (e.from || e.to) return e;
  if (to && to > today) e.to = 'Ngày kết thúc không được sau hôm nay.';
  const early = `Dữ liệu chỉ đồng bộ từ ${displayDay(EARLIEST_SYNC_DAY)}.`;
  if (from && from < EARLIEST_SYNC_DAY) e.from = early;
  else if (!from && to && to < EARLIEST_SYNC_DAY) e.to = early;
  if (e.from || e.to) return e;
  const end = to || today;
  if (from && from > end) e.from = 'Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.';
  else if (from && spanDays(from, end) > MAX_SYNC_DAYS) e.to = `Mỗi lần chỉ đồng bộ tối đa ${MAX_SYNC_DAYS} ngày (khoảng 3 năm).`;
  return e;
}

/**
 * Ngày bắt đầu server sẽ tự chọn khi để trống ô "Từ ngày" (contract 12.1): chưa có lần thành công thì 01/12/2024. Có rồi, gọi `last` là
 * `to` lớn nhất đã thành công: `lookbackDays` null thì ngày đầu của tháng trước tháng chứa `last`; (v1.13) có N thì ngày sớm hơn trong
 * `today − N` và `last`. v1.5: kết quả lớn hơn `to` thì lấy ngày đầu tháng của `to`. Chỉ để gợi ý trên form.
 */
export function defaultSyncFrom(runs: readonly SyncRun[], to: string, lookbackDays: number | null = null, today: string = to): string {
  const last = runs.filter(r => r.status === 'succeeded').map(r => r.to).sort().pop();
  if (!last) return FIRST_SYNC_FROM;
  let from: string;
  if (lookbackDays === null) {
    const [y, m] = last.split('-').map(Number);
    from = new Date(Date.UTC(y, m - 2, 1)).toISOString().slice(0, 10);
  } else {
    const [y, m, d] = today.split('-').map(Number);
    const back = new Date(Date.UTC(y, m - 1, d - lookbackDays)).toISOString().slice(0, 10);
    from = back < last ? back : last;
  }
  return from > to ? `${to.slice(0, 7)}-01` : from;
}

export interface SyncFailure {
  kind: 'running' | 'failed' | 'validation' | 'other';
  /** Lỗi gắn vào ô ngày (400 `validation`). */
  fields: RangeErrors;
  /** Câu báo chung, hiện trong form ngay trên nút Đồng bộ. */
  title: string | null;
  hint: string | null;
}

/** 409 `sync_running`, 502 `sync_failed`, 400 theo ô (contract mục 1, 12.1). */
export function syncFailure(p: Problem): SyncFailure {
  if (p.status === 409 && p.code === 'sync_running') {
    return {
      kind: 'running', fields: {},
      title: 'Đang có một lần đồng bộ khác chạy, có thể do người khác bấm.',
      hint: 'Chờ lần đó xong rồi thử lại. Số liệu trên màn đã được tải lại.',
    };
  }
  if (p.status === 502 && p.code === 'sync_failed') {
    const title = p.title ?? 'Đồng bộ TOS không thành công. Số liệu cũ vẫn giữ nguyên.';
    // Title của server có thể đã chỉ tới lịch sử; không lặp lại câu đó.
    return { kind: 'failed', fields: {}, title, hint: /lịch sử/i.test(title) ? null : 'Xem chi tiết lỗi trong lịch sử đồng bộ.' };
  }
  if (p.status === 400 && p.code !== 'xsrf_invalid') {
    const fields: RangeErrors = {};
    if (p.errors['from']?.length) fields.from = p.errors['from'].join(' ');
    if (p.errors['to']?.length) fields.to = p.errors['to'].join(' ');
    const attached = !!(fields.from || fields.to);
    return { kind: 'validation', fields, title: attached ? null : (p.title ?? 'Khoảng ngày chưa hợp lệ.'), hint: null };
  }
  const m = requestError(p, 'Không đồng bộ được.');
  return { kind: 'other', fields: {}, title: m.title, hint: m.hint };
}

/** Câu tóm tắt một lần chạy thành công. */
export function runSummary(r: SyncRun): string {
  const n = (v: number) => v.toLocaleString('vi-VN');
  return `${displayDay(r.from)}–${displayDay(r.to)}: ${n(r.containerRows)} dòng container, ${n(r.roroRows)} dòng RoRo, ${n(r.vesselRows)} chuyến tàu.`;
}

export const STATUS_LABEL: Record<SyncStatus, string> = { running: 'Đang chạy', succeeded: 'Thành công', failed: 'Lỗi' };

/** Thời gian chạy: "3 giây", "2 phút 05 giây". Chưa xong thì null. */
export function runDuration(r: Pick<SyncRun, 'startedAt' | 'finishedAt'>): string | null {
  if (!r.finishedAt) return null;
  const s = Math.max(0, Math.round((Date.parse(r.finishedAt) - Date.parse(r.startedAt)) / 1000));
  if (!Number.isFinite(s)) return null;
  return s < 60 ? `${s} giây` : `${Math.floor(s / 60)} phút ${String(s % 60).padStart(2, '0')} giây`;
}

// ----- Kỳ ghi nhận chuyến tàu (12.3) -----
export const REASON_MIN = 5;
export const REASON_MAX = 500;
export const MAX_SHIFT_MONTHS = 3;
const MONTH_RE = /^(\d{4})-(0[1-9]|1[0-2])$/;

export function isMonth(s: string): boolean {
  return MONTH_RE.test(s);
}

/** Lý do bắt buộc, 5–500 ký tự sau trim, kể cả khi trả về mặc định. */
export function validateReason(reason: string): string | null {
  const n = reason.trim().length;
  if (n === 0) return 'Nhập lý do đổi kỳ ghi nhận.';
  if (n < REASON_MIN) return `Lý do cần ít nhất ${REASON_MIN} ký tự.`;
  if (n > REASON_MAX) return `Lý do tối đa ${REASON_MAX} ký tự.`;
  return null;
}

export function addMonths(month: string, n: number): string {
  const [y, m] = month.split('-').map(Number);
  const d = new Date(Date.UTC(y, m - 1 + n, 1));
  return d.toISOString().slice(0, 7);
}

/** "2026-11" → "11/2026". */
export function displayMonth(month: string): string {
  const [y, m] = month.split('-');
  return `${m}/${y}`;
}

/**
 * Tháng gợi ý trong ô chọn, cũ nhất trước: các tháng tàu có mặt hoặc tác nghiệp (ATA, cập cầu, rời cầu, tác nghiệp cuối)
 * và ±3 tháng quanh kỳ mặc định, cộng kỳ đang dùng. Chỉ là gợi ý: server quyết định kỳ nào hợp lệ và trả thông điệp
 * (CR7, phase 2 sau review), nên FE không tự chặn theo số tháng.
 */
export function periodChoices(v: Pick<VesselVisit, 'defaultPeriod' | 'period' | 'ata' | 'berthDate' | 'atd' | 'lastWorkAt'>): string[] {
  const months = new Set<string>([v.period]);
  for (let i = -MAX_SHIFT_MONTHS; i <= MAX_SHIFT_MONTHS; i++) months.add(addMonths(v.defaultPeriod, i));
  const span = [v.ata, v.berthDate, v.atd, v.lastWorkAt].filter((x): x is string => !!x).map(iso => vnMonth(new Date(iso))).sort();
  if (span.length) {
    const last = span[span.length - 1];
    // Chặn vòng lặp vô hạn với dữ liệu lạ: tối đa 24 tháng.
    for (let m = span[0], n = 0; m <= last && n < 24; m = addMonths(m, 1), n++) months.add(m);
  }
  return [...months].filter(isMonth).sort();
}

/** FE chỉ kiểm dạng `yyyy-MM`; khoảng hợp lệ do server kiểm. */
export function validatePeriod(period: string): string | null {
  return isMonth(period) ? null : 'Chọn kỳ ghi nhận.';
}

export type PeriodField = 'period' | 'reason';

/** Lỗi khi lưu kỳ ghi nhận: theo ô (400) hoặc câu chung (404 và lỗi khác). */
export function periodFailure(p: Problem): { fields: Partial<Record<PeriodField, string>>; title: string | null; gone: boolean } {
  if (p.status === 400 && p.code !== 'xsrf_invalid') {
    const fields: Partial<Record<PeriodField, string>> = {};
    if (p.errors['period']?.length) fields.period = p.errors['period'].join(' ');
    if (p.errors['reason']?.length) fields.reason = p.errors['reason'].join(' ');
    return { fields, title: fields.period || fields.reason ? null : (p.title ?? 'Dữ liệu chưa hợp lệ.'), gone: false };
  }
  if (p.status === 404)
    return { fields: {}, title: 'Không tìm thấy chuyến tàu này nữa. Danh sách đã được tải lại.', gone: true };
  const m = requestError(p, 'Chưa lưu được kỳ ghi nhận.');
  return { fields: {}, title: m.hint ? `${m.title} ${m.hint}` : m.title, gone: false };
}

/** Tháng hiện tại theo giờ Việt Nam, "2026-12". */
export function vnMonth(d: Date = new Date()): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh', year: 'numeric', month: '2-digit' }).format(d).slice(0, 7);
}
