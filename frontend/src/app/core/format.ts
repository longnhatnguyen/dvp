import { ValueFormat } from './models';

const cache = new Map<number, Intl.NumberFormat>();

function nf(decimals: number): Intl.NumberFormat {
  let f = cache.get(decimals);
  if (!f) {
    f = new Intl.NumberFormat('vi-VN', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
    cache.set(decimals, f);
  }
  return f;
}

export function formatNumber(value: number, decimals = 0): string {
  return nf(decimals).format(value);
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

/** Tách giá trị và đơn vị để hiển thị số lớn + đơn vị nhỏ (vd "70,4" + "tỷ đ"). */
export function formatParts(value: number | null | undefined, format: ValueFormat, decimals: number, unit: string): ValueParts {
  if (value == null || Number.isNaN(value)) return { value: '—', unit: '' };
  const money = unit.replace('VND', 'đ');
  switch (format) {
    case 'currency': {
      const abs = Math.abs(value);
      if (abs >= 1e9) return { value: formatMoneyScaled(value / 1e9), unit: `tỷ ${money}` };
      if (abs >= 1e6) return { value: formatMoneyScaled(value / 1e6), unit: `triệu ${money}` };
      return { value: formatNumber(value, 0), unit: money };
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

export function formatSignedPercent(value: number, decimals = 1): string {
  const sign = value > 0 ? '+' : value < 0 ? '−' : '';
  return `${sign}${formatNumber(Math.abs(value), decimals)}%`;
}

export function formatDate(iso: string): string {
  const [y, m, d] = iso.split('-');
  return `${d}/${m}/${y}`;
}
