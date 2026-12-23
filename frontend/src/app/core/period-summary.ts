import { formatShort, formatValue, gap, Gap } from './format';
import { Alert, Dashboard, KpiValue, LiveDto } from './models';

/**
 * Câu mở đầu Tổng quan, sinh bằng mẫu câu (không dùng LLM, không gửi số ra ngoài). Contract v1.30: một câu về chỉ tiêu
 * chính (số kỳ này so với số kỳ so sánh), thêm một câu khi thời gian tàu ở cảng hoặc năng suất giải phóng tàu xấu đi.
 * Nêu hai con số thay vì %, nên mốc 0 hay âm vẫn đọc được.
 */

/** Chỉ tiêu chính của câu đầu: lấy mục đầu tiên có trong payload (theo quyền). */
const HEADLINE: { code: string; name: string }[] = [
  { code: 'teu', name: 'Sản lượng' },
  { code: 'vessel_calls', name: 'Số lượt tàu' },
  { code: 'roro_units', name: 'Số xe RoRo' },
];

/** Xấu đi từ mức này (so tương đối) mới nhắc ở câu thứ hai. */
const CONCERN = 0.1;

/** Số mục nghiêm trọng được gọi tên; quá số này thì ghi "và N mục khác". */
const MAX_NAMED = 4;

/** Viết thường chữ đầu để ghép giữa câu, trừ khi là chữ viết tắt ("TEU…"). */
function lowerFirst(s: string): string {
  const second = s.charAt(1);
  return second && second !== second.toUpperCase() ? s.charAt(0).toLowerCase() + s.slice(1) : s;
}

const PERIOD_PHRASE: Record<string, (index: number, year: number) => string> = {
  week: i => `tuần ${i}`,
  month: i => `tháng ${i}`,
  quarter: i => `quý ${i}`,
  year: (_, y) => `năm ${y}`,
  mtd: () => 'lũy kế tháng',
  qtd: () => 'lũy kế quý',
  ytd: () => 'lũy kế năm',
};

/** Số kèm đơn vị, không để rơi sang hai dòng. */
function amount(k: KpiValue, v: number): string {
  return formatValue(v, k.format, k.decimals, k.unit).replace(/ /g, '\u00a0');
}

function headline(k: KpiValue, name: string, d: Dashboard): { text: string; worse: boolean; compared: boolean } {
  const period = PERIOD_PHRASE[d.period.type]?.(d.period.index, d.period.year) ?? 'kỳ này';
  const ref = d.compare === 'prev' ? 'kỳ trước' : 'cùng kỳ năm trước';
  const head = `${name} ${period} đạt ${amount(k, k.value!)}`;
  if (k.previous == null) return { text: `${head}. Chưa có số ${ref} để so sánh.`, worse: false, compared: false };
  const g = gap(k.value!, k.previous, k.format, k.decimals, k.unit);
  if (g.met) return { text: `${head}, bằng ${ref}.`, worse: false, compared: true };
  return { text: `${head}, ${g.sign > 0 ? 'cao' : 'thấp'} hơn ${ref} (${amount(k, k.previous)}).`, worse: g.sign < 0, compared: true };
}

/** Vế đáng lo: ưu tiên thời gian tàu ở cảng, rồi năng suất giải phóng tàu. */
function concern(d: Dashboard): string | null {
  const ref = d.compare === 'prev' ? 'kỳ trước' : 'cùng kỳ';
  const worsened = (code: string, sign: 1 | -1): KpiValue | undefined => d.kpis.find(k =>
    k.code === code && k.value != null && k.previous != null && k.previous > 0 && sign * (k.value - k.previous) >= CONCERN * k.previous);
  const stay = worsened('port_stay', 1);
  if (stay) return `tàu nằm cảng lâu hơn: trung bình ${amount(stay, stay.value!)}, trong khi ${ref} chỉ ${amount(stay, stay.previous!)}.`;
  const bph = worsened('bph', -1);
  if (bph) return `năng suất giải phóng tàu giảm còn ${amount(bph, bph.value!)}, trong khi ${ref} đạt ${amount(bph, bph.previous!)}.`;
  return null;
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
  const main = HEADLINE.map(h => ({ h, k: d.kpis.find(x => x.code === h.code && x.value != null) })).find(x => x.k);
  const first = main ? headline(main.k!, main.h.name, d) : null;
  const parts: string[] = first ? [first.text] : [];
  const bad = concern(d);
  if (bad) {
    const opening = !first?.compared ? '' : first.worse ? 'Đáng lo hơn là ' : 'Tuy nhiên, ';
    parts.push(opening ? opening + bad : bad.charAt(0).toUpperCase() + bad.slice(1));
  }
  const ex = exceptions(d);
  if (ex) parts.push(ex + '.');
  return parts.join(' ');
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

/** Câu mở đầu màn Định kỳ: có kế hoạch thì nói mức hoàn thành, chưa nhập thì so kỳ như Tổng quan. */
export function opsPeriodSummary(d: Dashboard): string {
  const kpi = (code: string) => d.kpis.find(k => k.code === code && k.value != null);
  for (const h of HEADLINE) {
    const k = kpi(h.code);
    const plan = kpi(`${h.code === 'roro_units' ? 'roro' : h.code}_plan`);
    const pct = kpi(`${h.code === 'roro_units' ? 'roro' : h.code}_plan_pct`);
    if (!k || !plan || !pct) continue;
    const period = PERIOD_PHRASE[d.period.type]?.(d.period.index, d.period.year) ?? 'kỳ này';
    const head = `${h.name} ${period} đạt ${amount(k, k.value!)}, bằng ${amount(pct, pct.value!)} kế hoạch (${amount(plan, plan.value!)}).`;
    const bad = concern(d);
    return bad ? `${head} ${pct.value! < 100 ? 'Đáng lo hơn là' : 'Tuy nhiên,'} ${bad}` : head;
  }
  return periodSummary(d);
}

/** Câu mở đầu màn Hiện tại: tàu ở cầu, tàu chậm định mức, mức lấp đầy bãi. Phần nào không được xem thì không nói. */
export function liveSummary(d: LiveDto): string {
  const car = d.tab.startsWith('opr');
  const parts: string[] = [];
  if (d.vessels) {
    const slow = d.vessels.filter(v => v.status === 'slow').length;
    const rated = slow + d.vessels.filter(v => v.status === 'ok').length;
    if (!d.vessels.length) parts.push('Chưa có tàu nào đang làm hàng ở cầu.');
    else {
      const tail = slow ? `, ${slow} tàu chậm định mức` : rated === d.vessels.length ? ', không tàu nào chậm định mức' : '';
      parts.push(`Đang có ${d.vessels.length} tàu làm hàng ở cầu${tail}.`);
    }
  }
  const pct = d.reports.find(r => r.id === `${car ? 'opr' : 'opc'}_now_occupancy`)?.series[0]?.data[0];
  if (pct != null) parts.push(`${car ? 'Bãi ô tô' : 'Bãi'} lấp đầy ${formatValue(pct, 'percent', 1, '%')}.`);
  return parts.join(' ');
}
