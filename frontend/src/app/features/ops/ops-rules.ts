// Luật thuần của màn Điều hành (contract v1.19 mục 20) và màn Kế hoạch và định mức (20.5).
// Không phụ thuộc Angular để chạy spec bằng node:test.
import { formatNumber } from '../../core/format';
import type { LiveDto, LiveTrucks, LiveVessel, NormKey, OpsTargets, PlanKey, Report } from '../../core/models';
import type { TableModel } from '../../shared/report-table';
import { reportHasData } from '../../core/data-source';

/** Chế độ Hiện tại và chế độ TV tự tải lại sau bấy nhiêu mili giây (20.4, 20.6). */
export const AUTO_RELOAD_MS = 5 * 60 * 1000;

const VN_PARTS = new Intl.DateTimeFormat('vi-VN', {
  timeZone: 'Asia/Ho_Chi_Minh', day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit', hour12: false,
});

/** "Số liệu lúc 09:00 21/12" theo giờ Việt Nam; null (chưa đồng bộ) thì "Chưa đồng bộ". */
export function asOfText(asOf: string | null | undefined): string {
  if (!asOf) return 'Chưa đồng bộ';
  const d = new Date(asOf);
  if (Number.isNaN(d.getTime())) return `Số liệu lúc ${asOf}`;
  const p = Object.fromEntries(VN_PARTS.formatToParts(d).map(x => [x.type, x.value]));
  return `Số liệu lúc ${p['hour']}:${p['minute']} ${p['day']}/${p['month']}`;
}

/** "09:00 21/12" của một mốc giờ (vào cổng, tác nghiệp cuối); trống thì "—". */
export function shortTime(iso: string | null | undefined): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  const p = Object.fromEntries(VN_PARTS.formatToParts(d).map(x => [x.type, x.value]));
  return `${p['hour']}:${p['minute']} ${p['day']}/${p['month']}`;
}

const VN_DAY = new Intl.DateTimeFormat('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh', day: '2-digit', month: '2-digit', year: 'numeric' });

/** "HH:mm" (kèm `today` nếu có) khi cùng ngày với mốc số liệu; khác ngày thì "dd/MM HH:mm". */
export function clockText(iso: string | null | undefined, asOf: string | null | undefined, today = ''): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  const p = Object.fromEntries(VN_PARTS.formatToParts(d).map(x => [x.type, x.value]));
  const hm = `${p['hour']}:${p['minute']}`;
  const a = asOf ? new Date(asOf) : null;
  if (a && !Number.isNaN(a.getTime()) && VN_DAY.format(a) === VN_DAY.format(d)) return today ? `${hm} ${today}` : hm;
  return `${p['day']}/${p['month']} ${hm}`;
}

/** Tiến độ một chiều (Nhập hoặc Xuất) so kế hoạch: % đúng kể cả vượt, thanh tối đa 100%, phần còn lại không âm. */
export interface LegProgress { pct: number; bar: number; left: number }

export function legProgress(done: number, plan: number | null | undefined): LegProgress | null {
  if (plan == null || plan <= 0) return null;
  const pct = (done / plan) * 100;
  return { pct, bar: Math.max(0, Math.min(100, pct)), left: Math.max(0, plan - done) };
}

/** Tỷ trọng Nhập trong tổng đã làm (0–100); null khi chưa làm gì. Dùng cho tàu container không có tổng kế hoạch. */
export function dischargeShare(v: Pick<LiveVessel, 'discharged' | 'loaded'>): number | null {
  const done = (v.discharged ?? 0) + (v.loaded ?? 0);
  return done > 0 ? (v.discharged / done) * 100 : null;
}

/** Không có số nào: mọi KPI null, không có tàu, không có xe, mọi thẻ trống (chưa đồng bộ hoặc bãi trống). */
export function liveIsEmpty(d: Pick<LiveDto, 'kpis' | 'vessels' | 'trucks' | 'reports'>): boolean {
  return (
    d.kpis.every(k => k.value == null) &&
    !(d.vessels?.length) &&
    !(d.trucks?.rows.length) &&
    !d.reports.some(reportHasData)
  );
}

/** Trạng thái năng suất của tàu so với định mức: nhãn luôn đi kèm màu (màu không đứng một mình). */
export interface VesselBadge {
  tone: 'good' | 'critical' | 'none';
  label: string;
}

export function vesselBadge(v: Pick<LiveVessel, 'status' | 'norm' | 'productivity'>): VesselBadge {
  if (v.status === 'ok') return { tone: 'good', label: 'Đạt định mức' };
  if (v.status === 'slow') return { tone: 'critical', label: 'Chậm định mức' };
  if (v.norm == null) return { tone: 'none', label: 'Chưa nhập định mức' };
  return { tone: 'none', label: 'Chưa đủ số để tính' };
}

export interface VesselProgress {
  done: number;
  /** null khi không có tổng (tàu container: TOS không có số kế hoạch của tàu). */
  total: number | null;
  /** 0–100; null khi không có tổng. */
  pct: number | null;
  /** Phần Nhập, Xuất trên thanh tiến độ (% của tổng); null khi không có tổng. */
  dischargedPct: number | null;
  loadedPct: number | null;
}

/** Tiến độ làm hàng của tàu. Đã làm vượt tổng (dữ liệu chưa sạch) thì thanh dừng ở 100%, số vẫn ghi đúng. */
export function vesselProgress(v: Pick<LiveVessel, 'discharged' | 'loaded' | 'total'>): VesselProgress {
  const done = (v.discharged ?? 0) + (v.loaded ?? 0);
  if (v.total == null || v.total <= 0) return { done, total: v.total ?? null, pct: null, dischargedPct: null, loadedPct: null };
  const clamp = (x: number) => Math.max(0, Math.min(100, x));
  const dischargedPct = clamp((v.discharged / v.total) * 100);
  return {
    done,
    total: v.total,
    pct: (done / v.total) * 100,
    dischargedPct,
    loadedPct: clamp(Math.min((v.loaded / v.total) * 100, 100 - dischargedPct)),
  };
}

/** "125 phút" hoặc "2 giờ 05 phút" cho cột thời gian trong cảng. */
export function minutesText(minutes: number | null | undefined): string {
  if (minutes == null || !Number.isFinite(minutes)) return '—';
  const m = Math.max(0, Math.round(minutes));
  if (m < 60) return `${m} phút`;
  if (m < 1440) return m % 60 ? `${Math.floor(m / 60)} giờ ${m % 60} phút` : `${m / 60} giờ`;
  const days = Math.floor(m / 1440);
  const hours = Math.floor((m % 1440) / 60);
  return hours && days < 10 ? `${formatNumber(days)} ngày ${hours} giờ` : `${formatNumber(days)} ngày`;
}

/** Mức tô màu thời gian xe trong cảng: quá 24 giờ, quá 2 giờ, quá chuẩn (khi có chuẩn), trong chuẩn. */
export type TruckLevel = 'day' | 'long' | 'over' | 'ok';
export const LONG_MINUTES = 120;
export const DAY_MINUTES = 1440;

export function truckLevel(minutes: number, threshold: number | null): TruckLevel {
  if (minutes >= DAY_MINUTES) return 'day';
  if (minutes > LONG_MINUTES) return 'long';
  if (threshold != null && minutes > threshold) return 'over';
  return 'ok';
}

/** Lọc bảng xe theo thời gian trong cảng, các mức không chồng nhau: đến 2 giờ, trên 2 giờ, từ 1 ngày. */
export type TruckFilter = 'all' | 'short' | 'long' | 'day';

export function truckMatches(minutes: number, f: TruckFilter): boolean {
  if (f === 'all') return true;
  if (f === 'day') return minutes >= DAY_MINUTES;
  if (f === 'long') return minutes > LONG_MINUTES && minutes < DAY_MINUTES;
  return minutes <= LONG_MINUTES;
}

const OPERATION_NAMES: Record<string, string> = {
  HBAI: 'Hạ bãi', CAPR: 'Cấp rỗng', TRAR: 'Trả rỗng', LAYN: 'Lấy nguyên', NGTH: 'Nhập giao thẳng', XGTH: 'Xuất giao thẳng',
};

/** Tên mã tác nghiệp TOS (bảng DELIVERY_MODE); mã chưa có tên thì trả chính mã. */
export function operationName(code: string | null | undefined): string {
  return code ? (OPERATION_NAMES[code] ?? code) : '—';
}

/** "34H03310" → "34H-033.10", "34H0331" → "34H-0331"; dạng khác giữ nguyên. */
export function plateText(v: string | null | undefined): string {
  if (!v) return '—';
  return v.replace(/^(\d{2}[A-Z]{1,2})-?(\d{3})\.?(\d{2})$/, '$1-$2.$3').replace(/^(\d{2}[A-Z]{1,2})(\d{4})$/, '$1-$2');
}

/** Số container ISO 6346: "MSKU4570270" → "MSKU 457027-0"; dạng khác giữ nguyên. */
export function containerText(v: string | null | undefined): string {
  return v ? v.replace(/^([A-Z]{4})(\d{6})(\d)$/, '$1 $2-$3') : '—';
}

const VN_YEAR = new Intl.DateTimeFormat('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh', year: 'numeric' });

/** Giờ vào cổng: "09:00 21/12", thêm năm ("09:00 21/12/2025") khi khác năm của mốc số liệu. */
export function timeInText(iso: string | null | undefined, asOf: string | null | undefined): string {
  const t = shortTime(iso);
  if (!iso || !asOf) return t;
  const d = new Date(iso), a = new Date(asOf);
  if (Number.isNaN(d.getTime()) || Number.isNaN(a.getTime())) return t;
  const y = VN_YEAR.format(d);
  return y === VN_YEAR.format(a) ? t : `${t}/${y}`;
}

// ----- Thẻ so sánh hiện tại và bình quân (20.4) -----

export function isCompareReport(id: string): boolean {
  return /^(opc|opr)_now_compare/.test(id);
}

/** Năng suất cao là tốt; thời gian xe qua cảng thấp là tốt. */
export function compareDirection(id: string): 'HigherBetter' | 'LowerBetter' {
  return id.includes('gate') ? 'LowerBetter' : 'HigherBetter';
}

export interface CompareLead {
  value: number | null;
  /** "thấp hơn BQ tháng 99%"; null khi không có mốc so. */
  delta: string | null;
  tone: 'good' | 'bad' | 'flat' | null;
}

/** Dòng chốt: giá trị Hiện tại (cột 0) so định mức nếu có, không thì so BQ tháng (cột 2). */
export function compareLead(r: Report): CompareLead {
  const data = (r.series.find(s => s.role === 'actual') ?? r.series[0])?.data ?? [];
  const value = data[0] ?? null;
  const norm = r.thresholds?.[0]?.value ?? null;
  const refIdx = r.categories.indexOf('BQ tháng');
  const ref = norm ?? (refIdx >= 0 ? data[refIdx] ?? null : null);
  const refLabel = norm != null ? 'định mức' : 'BQ tháng';
  if (value == null || ref == null || ref === 0) return { value, delta: null, tone: null };
  // Cắt phần lẻ (không làm tròn) để 0,1 so với 30 không thành "thấp hơn 100%".
  const pct = Math.trunc(((value - ref) / Math.abs(ref)) * 100);
  if (pct === 0) return { value, delta: `ngang ${refLabel}`, tone: 'flat' };
  const higher = pct > 0;
  const good = higher === (compareDirection(r.id) === 'HigherBetter');
  return { value, delta: `${higher ? 'cao' : 'thấp'} hơn ${refLabel} ${formatNumber(Math.abs(pct))}%`, tone: good ? 'good' : 'bad' };
}

// ----- Kế hoạch và định mức (20.5) -----

export const PLAN_KEYS: readonly { key: PlanKey; label: string; unit: string }[] = [
  { key: 'container_teu_plan', label: 'Kế hoạch sản lượng container', unit: 'TEU' },
  { key: 'roro_units_plan', label: 'Kế hoạch sản lượng ô tô', unit: 'xe' },
];

export const NORM_KEYS: readonly { key: NormKey; label: string; unit: string; hint: string }[] = [
  { key: 'container_bph', label: 'Định mức năng suất container', unit: 'moves/h', hint: 'Dùng cho năng suất tàu và đường định mức ở màn Điều hành Container.' },
  { key: 'gate_minutes', label: 'Chuẩn thời gian xe qua cảng', unit: 'phút', hint: 'Xe ở trong cảng từ mốc này trở lên vào danh sách "quá chuẩn".' },
  { key: 'roro_uph', label: 'Định mức năng suất ô tô', unit: 'xe/h', hint: 'Dùng cho năng suất tàu RoRo ở màn Điều hành Ô tô.' },
];

export const TARGET_MAX = 10_000_000;
export const TARGET_YEAR_MIN = 2020;
export const TARGET_YEAR_MAX = 2100;

/**
 * Đọc ô nhập: trống là null (xoá); nhận dấu phẩy thập phân kiểu Việt ("12,5") và dấu chấm hàng nghìn ("1.250").
 * Một dấu chấm theo sau đúng 3 chữ số được coi là hàng nghìn; còn lại dấu chấm là dấu thập phân.
 * Sai luật (số âm, quá 10.000.000, quá 2 chữ số thập phân, không phải số) trả `error`.
 */
export function parseTarget(raw: string): { value: number | null; error: string | null } {
  const s = raw.trim().replace(/\s/g, '');
  if (!s) return { value: null, error: null };
  let normalized: string;
  if (s.includes(',')) {
    // Dấu phẩy thập phân: dấu chấm (nếu có) chỉ được là dấu hàng nghìn đúng nhóm 3 chữ số ("1.250,5"; không nhận "12,5.5").
    if (!/^-?\d{1,3}(\.\d{3})*,\d+$/.test(s) && !/^-?\d+,\d+$/.test(s)) return { value: null, error: 'Nhập một số, ví dụ 12.500 hoặc 25,5.' };
    normalized = s.replace(/\./g, '').replace(',', '.');
  }
  else if (/^\d{1,3}(\.\d{3})+$/.test(s)) normalized = s.replace(/\./g, '');
  else normalized = s;
  if (!/^-?\d+(\.\d+)?$/.test(normalized)) return { value: null, error: 'Nhập một số, ví dụ 12.500 hoặc 25,5.' };
  const value = Number(normalized);
  if (value < 0) return { value: null, error: 'Không nhập số âm.' };
  if (value > TARGET_MAX) return { value: null, error: `Tối đa ${formatNumber(TARGET_MAX)}.` };
  if ((normalized.split('.')[1]?.length ?? 0) > 2) return { value: null, error: 'Tối đa 2 chữ số thập phân.' };
  return { value, error: null };
}

/** Số hiện trong ô nhập: "12.500", "25,5"; null là ô trống. */
export function targetText(value: number | null | undefined): string {
  if (value == null) return '';
  return formatNumber(value, Number.isInteger(value) ? 0 : (String(value).split('.')[1]?.length ?? 0) > 1 ? 2 : 1);
}

/** Tổng kế hoạch cả năm; mọi tháng trống thì null. */
export function yearTotal(months: readonly (number | null)[]): number | null {
  return months.some(v => v != null) ? months.reduce<number>((t, v) => t + (v ?? 0), 0) : null;
}

/** Các ô đổi so với bản đã lưu, để nút Lưu chỉ bật khi có thay đổi và để báo "N ô chưa lưu". */
export function changedCells(saved: OpsTargets, draft: OpsTargets): number {
  let n = 0;
  for (const p of PLAN_KEYS) for (let i = 0; i < 12; i++) if ((saved.plans[p.key]?.[i] ?? null) !== (draft.plans[p.key]?.[i] ?? null)) n++;
  for (const k of NORM_KEYS) if ((saved.norms[k.key] ?? null) !== (draft.norms[k.key] ?? null)) n++;
  return n;
}

/** Bản trống (năm chưa có số nào) cùng dạng response, để form luôn đủ 12 ô mỗi loại. */
export function emptyTargets(year: number): OpsTargets {
  return {
    year,
    plans: { container_teu_plan: Array(12).fill(null), roro_units_plan: Array(12).fill(null) },
    norms: { container_bph: null, gate_minutes: null, roro_uph: null },
  };
}

/** Response có thể thiếu khoá hoặc thiếu tháng: chuẩn hoá về đủ 12 ô và đủ định mức. */
export function normalizeTargets(t: Partial<OpsTargets> & { year: number }): OpsTargets {
  const base = emptyTargets(t.year);
  for (const p of PLAN_KEYS) {
    const list = t.plans?.[p.key] ?? [];
    base.plans[p.key] = Array.from({ length: 12 }, (_, i) => (typeof list[i] === 'number' ? list[i] : null));
  }
  for (const k of NORM_KEYS) {
    const v = t.norms?.[k.key];
    base.norms[k.key] = typeof v === 'number' ? v : null;
  }
  return { ...base, updatedAt: t.updatedAt ?? null, updatedBy: t.updatedBy ?? null };
}

// ----- Bảng của danh sách tàu và xe quá chuẩn (bảng trong thẻ và file Excel) -----

type Cell = TableModel['rows'][number][number];
const txt = (v: string | null | undefined): Cell => ({ text: v || '—', raw: v || null });
const n = (v: number | null | undefined, decimals = 0, unit = ''): Cell => ({
  text: v == null ? '—' : `${formatNumber(v, decimals)}${unit ? ' ' + unit : ''}`,
  raw: v ?? null,
});

/** Danh sách tàu ở cầu: đơn vị "cont" hoặc "xe"; cột "Tổng", "Còn lại" chỉ khi có số (tàu RoRo). */
export function vesselsTable(vessels: readonly LiveVessel[], unit: string, rateUnit: string): TableModel {
  const withTotal = vessels.some(v => v.total != null);
  return {
    columns: [
      { label: 'Tàu', numeric: false }, { label: 'Chuyến', numeric: false }, { label: 'Hãng', numeric: false }, { label: 'Cầu', numeric: false },
      { label: 'Cập cầu', numeric: false }, { label: 'Nhập', numeric: true, unit }, { label: 'Xuất', numeric: true, unit },
      ...(withTotal ? [{ label: 'Tổng', numeric: true, unit }, { label: 'Còn lại', numeric: true, unit }] : []),
      { label: 'Năng suất', numeric: true, unit: rateUnit }, { label: 'Định mức', numeric: true, unit: rateUnit }, { label: 'Đánh giá', numeric: false },
    ],
    rows: vessels.map(v => [
      txt(v.shipId), txt(v.voyage), txt(v.operator), txt(v.berth), txt(shortTime(v.berthDate)), n(v.discharged), n(v.loaded),
      ...(withTotal ? [n(v.total), n(v.remaining)] : []),
      n(v.productivity, 1), n(v.norm, 1), txt(vesselBadge(v).label),
    ]),
  };
}

/** Xe quá chuẩn: cột "Biển số" chỉ khi `showPlate` (contract 20.4, kể cả trong Excel). */
export function trucksTable(t: LiveTrucks, asOf: string | null = null): TableModel {
  return {
    columns: [
      ...(t.showPlate ? [{ label: 'Biển số', numeric: false }] : []),
      { label: 'Tác nghiệp', numeric: false }, { label: 'Số container', numeric: false }, { label: 'Vị trí', numeric: false },
      { label: 'Thiết bị', numeric: false }, { label: 'Giờ vào cổng', numeric: false }, { label: 'Thời gian trong cảng', numeric: true, csv: 'Thời gian trong cảng (phút)' },
    ],
    rows: t.rows.map(r => [
      ...(t.showPlate ? [txt(r.truckNo)] : []),
      txt(r.operation), txt(r.cntrNo), txt(r.location), txt(r.equipment), txt(timeInText(r.timeIn, asOf)), { text: minutesText(r.minutes), raw: r.minutes },
    ]),
  };
}
