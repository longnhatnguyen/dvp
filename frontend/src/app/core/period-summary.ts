import { formatShort, formatValue, gap, Gap } from './format';
import { SHOW_MOCK_LABELS, planIsMockForTos } from './data-source';
import { Alert, Dashboard, KpiValue } from './models';

/**
 * Câu kết luận kỳ ở đầu Tổng quan, sinh bằng mẫu câu (không dùng LLM, không gửi số ra ngoài).
 * Gồm: tối đa 3 vế về sản lượng, doanh thu, lợi nhuận (vế nào có trong payload mới nói), so theo kịch bản
 * "So với" của response; rồi các mục nghiêm trọng và số mục theo mức, lấy từ danh sách cảnh báo.
 * Số trong câu lấy từ cùng hàm `gap()` với ô KPI, nên câu và ô luôn ra một số.
 */

/** Ba chỉ tiêu được nói trong câu, theo thứ tự này, kèm tên ngắn dùng giữa câu. */
const HEADLINE: { code: string; name: string }[] = [
  { code: 'teu', name: 'sản lượng' },
  { code: 'revenue', name: 'doanh thu' },
  { code: 'profit', name: 'lợi nhuận' },
];

/** Số mục nghiêm trọng được gọi tên; quá số này thì ghi "và N mục khác". */
const MAX_NAMED = 4;

interface Clause {
  text: string;
  /** 1 tốt, −1 xấu, 0 bằng mốc. */
  polarity: -1 | 0 | 1;
}

/** Viết thường chữ đầu để ghép giữa câu, trừ khi là chữ viết tắt ("QC06…", "TEU…"). */
function lowerFirst(s: string): string {
  const second = s.charAt(1);
  return second && second !== second.toUpperCase() ? s.charAt(0).toLowerCase() + s.slice(1) : s;
}

function upperFirst(s: string): string {
  return s.charAt(0).toUpperCase() + s.slice(1);
}

/** Độ lớn chênh lệch trong câu: số tiền ghi cả số tuyệt đối lẫn %, số % ghi điểm %, số đếm ghi %. */
function magnitude(k: KpiValue, g: Gap): string {
  if (k.format === 'currency') return g.pct ? `${g.abs} (${g.pct})` : g.abs;
  if (k.format === 'percent') return g.abs;
  return g.pct ?? g.abs;
}

function polarity(k: KpiValue, g: Gap): Clause['polarity'] {
  if (g.met || g.sign === 0 || k.direction === 'Neutral') return 0;
  const up = g.sign > 0;
  return (k.direction === 'HigherBetter') === up ? 1 : -1;
}

/** Lãi/lỗ thay cho số âm: "lỗ 1,23 tỷ", "lãi 2,00 tỷ". */
function profitWord(v: number): string {
  return `${v < 0 ? 'lỗ' : 'lãi'} ${formatShort(Math.abs(v), 'currency', 1)}`;
}

/**
 * Số hoặc mốc âm (lỗ): % không có nghĩa, nên nói thẳng hai con số. Lợi nhuận dùng chữ lãi/lỗ:
 * "lỗ 1,23 tỷ (cùng kỳ lỗ 3,50 tỷ)", "lỗ 1,23 tỷ, trong khi KH lãi 2,00 tỷ".
 */
function signedClause(k: KpiValue, name: string, value: number, reference: number, ref: string): Clause {
  const p: Clause['polarity'] = value === reference || k.direction === 'Neutral' ? 0 : (k.direction === 'HigherBetter') === value > reference ? 1 : -1;
  if (k.code === 'profit') {
    const same = value < 0 === reference < 0;
    const text = `${profitWord(value)}${same ? ` (${ref} ${profitWord(reference)})` : `, trong khi ${ref} ${profitWord(reference)}`}`;
    return { text, polarity: p };
  }
  return { text: `${name} ${formatShort(value, k.format, k.decimals)} (${ref} ${formatShort(reference, k.format, k.decimals)})`, polarity: p };
}

function clause(k: KpiValue, name: string, yoy: boolean): Clause | null {
  const reference = yoy ? k.previous : k.target;
  if (k.value == null || reference == null) return null;
  if (k.value < 0 || reference < 0) return signedClause(k, name, k.value, reference, yoy ? 'cùng kỳ' : 'KH');
  const g = gap(k.value, reference, k.format, k.decimals, k.unit);
  const p = polarity(k, g);
  const m = magnitude(k, g);
  if (yoy) {
    if (g.met) return { text: `${name} bằng cùng kỳ`, polarity: 0 };
    return { text: `${name} ${g.sign > 0 ? 'tăng' : 'giảm'} ${m}`, polarity: p };
  }
  const ref = k.targetLabel === 'Kế hoạch' ? 'KH' : k.targetLabel.toLowerCase();
  // v1.5.1: số TOS so với KH mock thì ghi rõ "KH mock" và không xếp vào vế tốt/xấu.
  const mockPlan = planIsMockForTos(k);
  const refText = mockPlan && SHOW_MOCK_LABELS ? `${ref} mock` : ref;
  if (g.met) return { text: `${name} đạt ${refText}`, polarity: 0 };
  return { text: `${name} ${g.sign > 0 ? 'vượt' : 'thấp hơn'} ${refText} ${m}`, polarity: mockPlan ? 0 : p };
}

/** Nối các vế; nếu tốt và xấu tách thành đúng hai nhóm liền nhau thì nối chỗ đổi chiều bằng "nhưng". */
function joinClauses(clauses: Clause[]): string {
  const signs = clauses.map(c => c.polarity).filter(p => p !== 0);
  const changes = signs.filter((p, i) => i > 0 && p !== signs[i - 1]).length;
  let seen: number | null = null;
  return clauses
    .map((c, i) => {
      const contrast = changes === 1 && c.polarity !== 0 && seen !== null && c.polarity !== seen;
      if (c.polarity !== 0) seen = c.polarity;
      return i === 0 ? c.text : `${contrast ? ', nhưng ' : ', '}${c.text}`;
    })
    .join('');
}

function exceptions(d: Dashboard): string {
  const critical = d.alerts.filter(a => a.severity === 'critical');
  const warning = d.alerts.filter(a => a.severity === 'warning');
  if (d.alerts.length === 0) {
    return d.kpis.some(k => k.status != null && k.status !== 'none') ? 'Tất cả chỉ tiêu đạt kế hoạch' : 'Kỳ này không có chỉ tiêu kế hoạch để so sánh';
  }
  const named = (list: Alert[]) => {
    const names = list.slice(0, MAX_NAMED).map(a => lowerFirst(a.title)).join(', ');
    return list.length > MAX_NAMED ? `${names} và ${list.length - MAX_NAMED} mục khác` : names;
  };
  if (critical.length === 0) return `${warning.length} mục cần theo dõi: ${named(warning)}`;
  const head = `${critical.length} mục nghiêm trọng: ${named(critical)}`;
  return warning.length ? `${head}; ${warning.length} mục cần theo dõi` : head;
}

export function periodSummary(d: Dashboard): string {
  const yoy = d.compare === 'yoy';
  const clauses = HEADLINE.map(h => {
    const k = d.kpis.find(x => x.code === h.code);
    return k ? clause(k, h.name, yoy) : null;
  }).filter((c): c is Clause => c !== null);
  const hasHeadlineKpi = HEADLINE.some(h => d.kpis.some(k => k.code === h.code));

  const parts: string[] = [];
  if (clauses.length) {
    const body = joinClauses(clauses);
    parts.push(yoy ? `So với cùng kỳ ${d.period.year - 1}, ${body}` : upperFirst(body));
  } else if (yoy && hasHeadlineKpi) {
    parts.push('Chưa có số liệu cùng kỳ năm trước để so sánh');
  }
  // Cảnh báo luôn tính theo KH và chỉ tiêu; khi đang so cùng kỳ thì nói rõ để không lẫn.
  const ex = exceptions(d);
  parts.push(yoy && d.alerts.length ? `Theo KH và chỉ tiêu, ${lowerFirst(ex)}` : ex);
  return parts.map(p => p + '.').join(' ');
}

/**
 * Dòng chi tiết của một cảnh báo. API v1.1 có `value`, `reference` thì tự định dạng bằng cùng hàm với ô KPI
 * (contract mục 8 và 11); API cũ thì dùng nguyên `detail`.
 */
export function alertDetail(a: Alert): string {
  if (a.value == null || a.reference == null || !a.format) return a.detail;
  const unit = a.unit ?? '';
  // Cảnh báo luôn là mục lệch: nếu làm tròn ra chênh 0 (85,04% so với ngưỡng 85%) thì thêm chữ số thập phân.
  let decimals = a.decimals ?? 1;
  let g = gap(a.value, a.reference, a.format, decimals, unit);
  for (let extra = 0; g.sign === 0 && a.value !== a.reference && a.format !== 'currency' && extra < 2; extra++) {
    decimals += 1;
    g = gap(a.value, a.reference, a.format, decimals, unit);
  }
  const ref = a.referenceKind === 'threshold' ? 'chỉ tiêu ' : a.referenceKind === 'plan' ? 'KH ' : 'so với ';
  return `${formatValue(a.value, a.format, decimals, unit)} · ${ref}${formatShort(a.reference, a.format, decimals)} · ${g.text}`;
}
