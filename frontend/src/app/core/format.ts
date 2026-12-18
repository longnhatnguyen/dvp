import { Direction, KpiValue, ValueFormat } from './models';

const cache = new Map<number, Intl.NumberFormat>();

function nf(decimals: number): Intl.NumberFormat {
  let f = cache.get(decimals);
  if (!f) {
    f = new Intl.NumberFormat('vi-VN', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
    cache.set(decimals, f);
  }
  return f;
}

/** Định dạng vi-VN, số âm dùng dấu trừ chuẩn "−" thay cho gạch nối. */
export function formatNumber(value: number, decimals = 0): string {
  return nf(decimals).format(value).replace('-', '−');
}

export interface ValueParts {
  value: string;
  unit: string;
}

/**
 * Số đã quy đổi sang triệu/tỷ: tối đa 4 chữ số có nghĩa, tức 2 chữ số thập phân khi phần nguyên dưới 10
 * ("1,04 triệu"), còn lại 1 ("26,5 tỷ"). Cùng quy tắc với ValueFormat ở API (contract mục 11).
 */
function formatMoneyScaled(v: number): string {
  return formatNumber(v, Math.abs(v) < 9.995 ? 2 : 1);
}

/**
 * Từ mốc này trở lên ghi "tỷ" (contract mục 11, CR7 bổ sung sau soát của VAN_DIJK): 999,95 triệu làm tròn 1 chữ số
 * thập phân sẽ ra "1.000,0 triệu", nên chuyển sang "1,00 tỷ".
 */
const BILLION_FROM = 999_950_000;

/** Cùng lý do với BILLION_FROM: 999.999,5 đ làm tròn sẽ ra "1.000.000 đ", nên chuyển sang "1,00 triệu". */
const MILLION_FROM = 999_999.5;

/** Số tiền theo contract mục 11, chưa ghép đơn vị của KPI: { "26,5", "tỷ" }, { "229.677", "" }. */
function moneyParts(value: number): { value: string; scale: 'tỷ' | 'triệu' | '' } {
  const abs = Math.abs(value);
  if (abs >= BILLION_FROM) return { value: formatMoneyScaled(value / 1e9), scale: 'tỷ' };
  if (abs >= MILLION_FROM) return { value: formatMoneyScaled(value / 1e6), scale: 'triệu' };
  return { value: formatNumber(value, 0), scale: '' };
}

/** Tách giá trị và đơn vị để hiển thị số lớn + đơn vị nhỏ (vd "70,4" + "tỷ đ"). */
export function formatParts(value: number | null | undefined, format: ValueFormat, decimals: number, unit: string): ValueParts {
  if (value == null || Number.isNaN(value)) return { value: '—', unit: '' };
  const money = unit.replace('VND', 'đ');
  switch (format) {
    case 'currency': {
      const m = moneyParts(value);
      return { value: m.value, unit: m.scale ? `${m.scale} ${money}` : money };
    }
    case 'percent':
      return { value: formatNumber(value, decimals), unit: '%' };
    default:
      return { value: formatNumber(value, decimals), unit };
  }
}

export function formatValue(value: number | null | undefined, format: ValueFormat, decimals: number, unit: string): string {
  const p = formatParts(value, format, decimals, unit);
  if (!p.unit) return p.value;
  return p.unit === '%' ? `${p.value}%` : `${p.value} ${p.unit}`;
}

const compactCache = new Map<number, Intl.NumberFormat>();

/** Tối đa `max` chữ số thập phân, bỏ số 0 thừa (1,1 chứ không 1,10). */
function nfCompact(max: number): Intl.NumberFormat {
  let f = compactCache.get(max);
  if (!f) {
    f = new Intl.NumberFormat('vi-VN', { minimumFractionDigits: 0, maximumFractionDigits: max });
    compactCache.set(max, f);
  }
  return f;
}

export interface AxisScale {
  div: number;
  suffix: string;
}

/**
 * Một đơn vị cho cả trục, chọn theo giá trị lớn nhất của dữ liệu — tránh trục lẫn
 * "1,1 tr" với "900.000" khi mỗi vạch tự chọn đơn vị riêng.
 */
export function axisScale(maxAbs: number, format: ValueFormat): AxisScale {
  if (format === 'percent') return { div: 1, suffix: '%' };
  if (maxAbs >= 1e9) return { div: 1e9, suffix: ' tỷ' };
  if (maxAbs >= 1e6) return { div: 1e6, suffix: ' tr' };
  return { div: 1, suffix: '' };
}

/** Nhãn gọn theo đơn vị của trục: 60 tỷ, 0,85 tr, 68.000, −1,2 tỷ (dấu trừ chuẩn). */
export function formatScaled(value: number, scale: AxisScale, maxDecimals = 2): string {
  if (value === 0) return scale.suffix === '%' ? '0%' : '0';
  const sign = value < 0 ? '−' : '';
  return `${sign}${nfCompact(maxDecimals).format(Math.abs(value) / scale.div)}${scale.suffix}`;
}

/** % có dấu. Dấu theo số đã làm tròn: 0,04% ghi "0,0%", không phải "+0,0%". */
export function formatSignedPercent(value: number, decimals = 1): string {
  const shown = formatNumber(Math.abs(value), decimals);
  const zero = /^[0,.]+$/.test(shown);
  const sign = zero ? '' : value > 0 ? '+' : value < 0 ? '−' : '';
  return `${sign}${shown}%`;
}

export function formatDate(iso: string): string {
  const [y, m, d] = iso.split('-');
  return `${d}/${m}/${y}`;
}

// ===== Chênh lệch so với mốc (KH, chỉ tiêu, cùng kỳ) =====
// Ô KPI, cảnh báo và câu kết luận cùng dùng các hàm dưới đây, để một chênh lệch chỉ có một cách viết.

/**
 * Chênh dưới ngưỡng này (% so với mốc) thì coi như bằng mốc: không tô màu.
 * Phải trùng KpiRegistry.MetThresholdPct ở API, nếu không ô KPI sẽ nói hai điều trái nhau.
 */
export const MET_THRESHOLD_PCT = 0.05;

export type Tone = 'good' | 'bad' | 'neutral';

export interface Gap {
  /** Chiều của chênh lệch trên số đã làm tròn như khi hiển thị. */
  sign: -1 | 0 | 1;
  /** Coi như bằng mốc. */
  met: boolean;
  /** Độ lớn, không dấu: "1,02 tỷ", "1.738", "2,3" (chỉ tiêu dạng %: chênh thẳng, không đơn vị). */
  abs: string;
  /** Độ lớn tương đối, không dấu: "3,7%". Null với chỉ tiêu dạng % (đã ghi bằng chênh thẳng), khi mốc bằng 0 hoặc số âm. */
  pct: string | null;
  /** Đủ dấu, dùng trong ô và cảnh báo: "−1,02 tỷ (−3,7%)", "+1.738 (+2,6%)", "−2,3" (chỉ tiêu dạng %). */
  text: string;
}

function round(v: number, digits: number): number {
  const f = 10 ** digits;
  return Math.round(v * f) / f;
}

function signChar(v: number): string {
  return v > 0 ? '+' : v < 0 ? '−' : '';
}

/**
 * Chênh lệch giữa số thực hiện và mốc.
 * - Số tiền: số tuyệt đối theo contract mục 11 kèm % ("−1,02 tỷ (−3,7%)").
 * - Chỉ tiêu dạng %: chênh thẳng giữa hai tỷ lệ ("−2,3"), không đơn vị và không ghi % tương đối, để không đọc nhầm
 *   thành tăng/giảm tương đối (user chốt 18/12/2026: bỏ chữ "điểm %").
 * - Số đếm: số tuyệt đối kèm % ("+3 (+3,8%)"), đơn vị đã có ở số chính.
 * % và điểm % luôn tính trên giá trị thô; số tuyệt đối là hiệu thô rồi mới làm tròn để hiện (CR7 chốt sau soát của
 * VAN_DIJK). "Coi như bằng mốc" thì xét như API (KpiRegistry.Status): trên số đã làm tròn theo decimals.
 */
export function gap(value: number, reference: number, format: ValueFormat, decimals: number, unit = ''): Gap {
  const money = format === 'currency';
  const raw = value - reference;
  const shown = money ? Math.round(raw) : round(raw, decimals);
  // % so với mốc bằng 0 hoặc khi số/mốc âm (lỗ) không có nghĩa: chỉ ghi số tuyệt đối.
  const ratio = reference === 0 || reference < 0 || value < 0 ? null : (raw / Math.abs(reference)) * 100;
  const v = round(value, decimals);
  const r = round(reference, decimals);
  const met = shown === 0 || (r !== 0 && (Math.abs(v - r) / Math.abs(r)) * 100 < MET_THRESHOLD_PCT);

  let abs: string;
  if (format === 'percent') abs = formatNumber(Math.abs(shown), decimals);
  else if (money) {
    const m = moneyParts(Math.abs(shown));
    abs = `${m.value} ${m.scale || 'đ'}`;
  } else abs = formatNumber(Math.abs(shown), decimals);

  const pctRounded = ratio === null ? 0 : round(ratio, 1);
  const pct = format === 'percent' || ratio === null ? null : `${formatNumber(Math.abs(pctRounded), 1)}%`;
  // Không có % đi kèm (mốc bằng 0, số âm) thì số đếm phải tự mang đơn vị: "+5 lượt", không phải "+5".
  if (format === 'number' && pct === null && unit) abs = `${abs} ${unit}`;
  const text = `${signChar(shown)}${abs}${pct === null ? '' : ` (${signChar(pctRounded)}${pct})`}`;
  return { sign: Math.sign(shown) as Gap['sign'], met, abs, pct, text };
}

/** Tốt hay xấu theo chiều tốt của chỉ tiêu. Bằng mốc hoặc chỉ tiêu trung tính thì không tô màu. */
export function gapTone(g: Gap, direction: Direction): Tone {
  if (g.met || g.sign === 0 || direction === 'Neutral') return 'neutral';
  const up = g.sign > 0;
  return direction === 'HigherBetter' ? (up ? 'good' : 'bad') : up ? 'bad' : 'good';
}

/** Số gọn làm mốc so sánh, không lặp đơn vị của số chính: "27,5 tỷ", "1,05 triệu", "629.074 đ", "39,9%", "65.890". */
export function formatShort(value: number, format: ValueFormat, decimals: number): string {
  if (format === 'currency') {
    const m = moneyParts(value);
    return `${m.value} ${m.scale || 'đ'}`;
  }
  return format === 'percent' ? `${formatNumber(value, decimals)}%` : formatNumber(value, decimals);
}

/** "Kế hoạch" viết tắt thành "KH"; "Chỉ tiêu" giữ nguyên. */
export function targetShort(targetLabel: string): string {
  return targetLabel === 'Kế hoạch' ? 'KH' : targetLabel;
}

export interface CompareLine {
  kind: 'plan' | 'yoy';
  /** "KH", "Chỉ tiêu" hoặc "Cùng kỳ". */
  label: string;
  /** Số mốc: "27,5 tỷ". */
  reference: string;
  gap: Gap;
}

/** Dòng so với KH (hoặc chỉ tiêu) và dòng so với cùng kỳ của một chỉ tiêu. Thiếu số nào thì bỏ dòng đó. */
export function kpiComparisons(k: KpiValue): CompareLine[] {
  const lines: CompareLine[] = [];
  if (k.value == null) return lines;
  if (k.target != null)
    lines.push({ kind: 'plan', label: targetShort(k.targetLabel), reference: formatShort(k.target, k.format, k.decimals), gap: gap(k.value, k.target, k.format, k.decimals, k.unit) });
  if (k.previous != null)
    lines.push({ kind: 'yoy', label: 'Cùng kỳ', reference: formatShort(k.previous, k.format, k.decimals), gap: gap(k.value, k.previous, k.format, k.decimals, k.unit) });
  return lines;
}
