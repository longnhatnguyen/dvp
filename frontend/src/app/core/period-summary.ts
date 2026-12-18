import { formatShort, formatValue, gap, Gap } from './format';
import { Alert, Dashboard, KpiValue } from './models';

/**
 * Câu kết luận kỳ ở đầu Tổng quan, sinh bằng mẫu câu (không dùng LLM, không gửi số ra ngoài).
 * Contract v1.7: so theo `compareLabel` (kỳ trước hoặc cùng kỳ). Gồm các vế về sản lượng, lượt tàu, số xe RoRo (vế nào
 * có trong payload mới nói),
 * rồi các mục vượt ngưỡng lấy từ danh sách cảnh báo. Số trong câu lấy từ cùng hàm `gap()` với ô KPI.
 */

/** Chỉ tiêu được nói trong câu, theo thứ tự này, kèm tên ngắn dùng giữa câu. */
const HEADLINE: { code: string; name: string }[] = [
  { code: 'teu', name: 'sản lượng' },
  { code: 'vessel_calls', name: 'lượt tàu' },
  { code: 'roro_units', name: 'số xe RoRo' },
];

/** Số mục nghiêm trọng được gọi tên; quá số này thì ghi "và N mục khác". */
const MAX_NAMED = 4;

/** Viết thường chữ đầu để ghép giữa câu, trừ khi là chữ viết tắt ("TEU…"). */
function lowerFirst(s: string): string {
  const second = s.charAt(1);
  return second && second !== second.toUpperCase() ? s.charAt(0).toLowerCase() + s.slice(1) : s;
}

/** Độ lớn chênh lệch trong câu: số tiền ghi cả số tuyệt đối lẫn %, số % ghi chênh thẳng, số đếm ghi %. */
function magnitude(k: KpiValue, g: Gap): string {
  if (k.format === 'currency') return g.pct ? `${g.abs} (${g.pct})` : g.abs;
  if (k.format === 'percent') return g.abs;
  return g.pct ?? g.abs;
}

/** Vế so với kỳ so sánh (`ref`: "cùng kỳ", "kỳ trước"). Số hoặc mốc âm thì % không có nghĩa: nói thẳng hai con số. */
function clause(k: KpiValue, name: string, ref: string): string | null {
  if (k.value == null || k.previous == null) return null;
  if (k.value < 0 || k.previous < 0)
    return `${name} ${formatShort(k.value, k.format, k.decimals)} (${ref} ${formatShort(k.previous, k.format, k.decimals)})`;
  const g = gap(k.value, k.previous, k.format, k.decimals, k.unit);
  if (g.met) return `${name} bằng ${ref}`;
  return `${name} ${g.sign > 0 ? 'tăng' : 'giảm'} ${magnitude(k, g)}`;
}

function exceptions(d: Dashboard): string {
  const critical = d.alerts.filter(a => a.severity === 'critical');
  const warning = d.alerts.filter(a => a.severity === 'warning');
  if (d.alerts.length === 0) {
    return d.kpis.some(k => k.status != null && k.status !== 'none') ? 'Không có chỉ tiêu nào vượt ngưỡng' : '';
  }
  const named = (list: Alert[]) => {
    const names = list.slice(0, MAX_NAMED).map(a => lowerFirst(a.title)).join(', ');
    return list.length > MAX_NAMED ? `${names} và ${list.length - MAX_NAMED} mục khác` : names;
  };
  if (critical.length === 0) return `${warning.length} mục cần theo dõi: ${named(warning)}`;
  const head = `${critical.length} mục vượt ngưỡng nghiêm trọng: ${named(critical)}`;
  return warning.length ? `${head}; ${warning.length} mục cần theo dõi` : head;
}

export function periodSummary(d: Dashboard): string {
  const ref = d.compare === 'prev' ? 'kỳ trước' : 'cùng kỳ';
  const clauses = HEADLINE.map(h => {
    const k = d.kpis.find(x => x.code === h.code);
    return k ? clause(k, h.name, ref) : null;
  }).filter((c): c is string => c !== null);
  const hasHeadlineKpi = HEADLINE.some(h => d.kpis.some(k => k.code === h.code));

  const parts: string[] = [];
  if (clauses.length) parts.push(`So với ${lowerFirst(d.compareLabel || `Cùng kỳ ${d.period.year - 1}`)}, ${clauses.join(', ')}`);
  else if (hasHeadlineKpi) parts.push(`Chưa có số liệu ${d.compare === 'prev' ? 'kỳ trước' : 'cùng kỳ năm trước'} để so sánh`);
  const ex = exceptions(d);
  if (ex) parts.push(ex);
  return parts.map(p => p + '.').join(' ');
}

/**
 * Dòng chi tiết của một cảnh báo. Có `value`, `reference` thì tự định dạng bằng cùng hàm với ô KPI
 * (contract mục 8 và 11); thiếu thì dùng nguyên `detail`.
 */
export function alertDetail(a: Alert): string {
  if (a.value == null || a.reference == null || !a.format) return a.detail;
  const unit = a.unit ?? '';
  // Cảnh báo luôn là mục lệch: nếu làm tròn ra chênh 0 (25,04% so với ngưỡng 25%) thì thêm chữ số thập phân.
  let decimals = a.decimals ?? 1;
  let g = gap(a.value, a.reference, a.format, decimals, unit);
  for (let extra = 0; g.sign === 0 && a.value !== a.reference && a.format !== 'currency' && extra < 2; extra++) {
    decimals += 1;
    g = gap(a.value, a.reference, a.format, decimals, unit);
  }
  const ref = a.referenceKind === 'threshold' ? 'ngưỡng ' : 'so với ';
  return `${formatValue(a.value, a.format, decimals, unit)} · ${ref}${formatShort(a.reference, a.format, decimals)} · ${g.text}`;
}
