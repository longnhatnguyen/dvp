import { axisScale, formatScaled, formatShort, formatSignedPercent, formatValue } from '../core/format';
import { CompareMode, Dashboard, Direction, Report, Threshold } from '../core/models';
import { ChartPalette } from '../core/theme';
import { ChartOption } from './echart';

interface TooltipParam {
  seriesName: string;
  value: number | null | [string, number];
  marker: string;
  axisValueLabel?: string;
  name: string;
}

const FONT = 'Inter Variable, system-ui, "Segoe UI", sans-serif';

const HTML_ESCAPES: Record<string, string> = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };

/** ECharts gán tooltip bằng innerHTML, nên mọi chuỗi lấy từ dữ liệu (hãng tàu, khu bãi, phòng ban...) phải escape. */
function esc(s: string | null | undefined): string {
  return (s ?? '').replace(/[&<>"']/g, ch => HTML_ESCAPES[ch]);
}
const DIMMED = 0.38;
/**
 * Cột "bình thường" (đạt, hoặc biểu đồ cơ cấu): xám trung tính, để màu chỉ còn cho mục lệch (P1-3).
 * Trộn sẵn thành màu đặc thay vì dùng opacity, vì opacity làm mờ luôn nhãn số của cột.
 */
function neutral(p: ChartPalette): string {
  const hex = (c: string) => [1, 3, 5].map(i => parseInt(c.slice(i, i + 2), 16));
  const [a, b] = [hex(p.inkMuted), hex(p.surface)];
  return '#' + a.map((x, i) => Math.round(x * 0.55 + b[i] * 0.45).toString(16).padStart(2, '0')).join('');
}

type BarStatus = 'warning' | 'critical' | null;

const STATUS_WORD: Record<'warning' | 'critical', string> = { warning: 'Cần theo dõi', critical: 'Nghiêm trọng' };

/**
 * Chiều tốt của thước đo trong báo cáo thanh ngang. Ưu tiên KPI gắn với báo cáo (report.kpiCode, API v1.1).
 * API cũ: suy từ ngưỡng cảnh báo tăng dần (ngưỡng tối ưu 70% → quá tải 85%: càng cao càng xấu).
 * Không suy được thì trả null và không tô màu cột nào, để không đoán sai chiều.
 */
function badDirection(report: Report, direction: Direction | null): 'up' | 'down' | null {
  if (direction === 'HigherBetter') return 'down';
  if (direction === 'LowerBetter') return 'up';
  const t = report.thresholds ?? [];
  const warn = t.find(x => x.severity === 'warning');
  const crit = t.find(x => x.severity === 'critical');
  if (warn && crit && warn.value !== crit.value) return crit.value > warn.value ? 'up' : 'down';
  return null;
}

/**
 * Cảnh báo cẩu của API chỉ bật khi năng suất dưới 0,9 × chỉ tiêu (DashboardService.Alerts). API không gửi hệ số này,
 * nên chép ở đây: cột cẩu tô "Cần theo dõi" đúng khi mục "Cần chú ý" có cẩu đó.
 */
const TARGET_ALERT_RATIO: Record<string, number> = { op_cranes: 0.9 };

/**
 * Mức của một cột so với các ngưỡng: vượt ngưỡng nghiêm trọng, vượt ngưỡng cảnh báo hoặc lệch chỉ tiêu.
 * So trên số thô như cảnh báo của API (khu bãi 85,04% là quá tải dù hiện "85,0%"), không trên số đã làm tròn.
 */
function barStatus(v: number | null, thresholds: Threshold[], bad: 'up' | 'down' | null, targetRatio: number): BarStatus {
  if (v == null || bad === null) return null;
  const limit = (t: Threshold) => (t.severity === 'target' ? t.value * targetRatio : t.value);
  const beyond = (t: Threshold) => (bad === 'up' ? v > limit(t) : v < limit(t));
  if (thresholds.some(t => t.severity === 'critical' && beyond(t))) return 'critical';
  if (thresholds.some(t => t.severity !== 'critical' && beyond(t))) return 'warning';
  return null;
}

/** Id của thẻ cầu lợi nhuận do FE dựng (không có ở API). */
export const BRIDGE_ID = 'fe_profit_bridge';

/** Chênh lệch "Khác" (lợi nhuận không khớp doanh thu − chi phí) chỉ hiện khi quá 0,1 tỷ. */
const BRIDGE_OTHER_MIN = 1e8;

/**
 * Tác động của một cột chênh trong cầu lợi nhuận. Chênh hiện ra "0 đ" thì trung tính: không ghi tăng/giảm, không tô
 * xanh đỏ. Biểu đồ và bảng dùng chung hàm này để nói cùng một điều.
 */
export function bridgeEffect(v: number): 'up' | 'down' | 'none' {
  const shown = Math.round(v);
  return shown > 0 ? 'up' : shown < 0 ? 'down' : 'none';
}

/**
 * Cầu lợi nhuận (P1-1): từ lợi nhuận KH (hoặc cùng kỳ, theo "So với") qua chênh lệch doanh thu và chênh lệch chi phí
 * tới lợi nhuận thực hiện. Mỗi cột giữa là tác động lên lợi nhuận: chi phí vượt KH ghi số âm. Thiếu số thì trả null.
 */
export function buildProfitBridge(d: Dashboard): Report | null {
  const yoy = d.compare === 'yoy';
  const pick = (code: string) => {
    const k = d.kpis.find(x => x.code === code);
    const ref = k ? (yoy ? k.previous : k.target) : null;
    return k && k.value != null && ref != null ? { value: k.value, ref } : null;
  };
  const revenue = pick('revenue'), cost = pick('cost'), profit = pick('profit');
  if (!revenue || !cost || !profit) return null;
  const dRevenue = revenue.value - revenue.ref;
  const dCost = -(cost.value - cost.ref);
  const other = profit.value - profit.ref - dRevenue - dCost;
  const withOther = Math.abs(other) > BRIDGE_OTHER_MIN;
  const start = yoy ? `LN cùng kỳ ${d.period.year - 1}` : 'LN kế hoạch';
  return {
    id: BRIDGE_ID,
    title: yoy ? 'Cầu lợi nhuận: cùng kỳ → thực hiện' : 'Cầu lợi nhuận: kế hoạch → thực hiện',
    subtitle: `${d.period.label} · tác động lên lợi nhuận`,
    kind: 'waterfall',
    unit: 'VND',
    format: 'currency',
    decimals: 1,
    categories: [start, 'Doanh thu', 'Chi phí', ...(withOther ? ['Khác'] : []), 'LN thực hiện'],
    series: [{ name: 'Giá trị', role: 'actual', data: [profit.ref, dRevenue, dCost, ...(withOther ? [other] : []), profit.value] }],
    note:
      `Tính từ ba chỉ tiêu Doanh thu, Chi phí, Lợi nhuận trước thuế. Doanh thu cao hơn ${yoy ? 'cùng kỳ' : 'KH'} làm tăng lợi nhuận, ` +
      `chi phí cao hơn làm giảm lợi nhuận. Cột "Khác" chỉ hiện khi phần chênh không giải thích được bằng doanh thu và chi phí quá 0,1 tỷ.`,
  };
}

/** Dựng option ECharts theo loại báo cáo. Mọi biểu đồ dùng 1 trục giá trị duy nhất. */
export function buildChartOption(report: Report, p: ChartPalette, compare: CompareMode, direction: Direction | null = null): ChartOption | null {
  switch (report.kind) {
    case 'bar-vs-line': return barVsLine(report, p, compare);
    case 'line': return lines(report, p);
    case 'stacked-bar': return stacked(report, p);
    case 'hbar': return hbar(report, p, direction);
    case 'calendar': return calendar(report, p);
    case 'waterfall': return waterfall(report, p, compare);
    default: return null;
  }
}

function fmt(report: Report, v: number | null | undefined): string {
  return formatValue(v, report.format, report.decimals, report.unit);
}

function base(p: ChartPalette): ChartOption {
  return {
    animationDuration: 300,
    textStyle: { fontFamily: FONT, color: p.inkMuted, fontSize: 12 },
    tooltip: {
      backgroundColor: p.surface,
      borderColor: p.axis,
      borderWidth: 1,
      padding: [8, 10],
      textStyle: { color: p.ink, fontSize: 12, fontFamily: FONT },
      extraCssText: 'box-shadow:0 4px 16px rgba(0,0,0,.12);border-radius:8px;',
      confine: true,
    },
  };
}

function legend(p: ChartPalette): object {
  return {
    top: 0,
    left: 0,
    itemWidth: 12,
    itemHeight: 8,
    itemGap: 16,
    icon: 'roundRect',
    textStyle: { color: p.inkMuted, fontSize: 12, fontFamily: FONT },
  };
}

function categoryAxis(report: Report, p: ChartPalette): object {
  return {
    type: 'category',
    data: report.categories,
    axisLine: { lineStyle: { color: p.axis } },
    axisTick: { show: false },
    axisLabel: { color: p.inkMuted, fontSize: 11 },
  };
}

/** Giá trị tuyệt đối lớn nhất — quyết định đơn vị chung của trục (tỷ / tr / số đầy đủ). */
function maxAbs(...lists: ReadonlyArray<number | null>[]): number {
  let m = 0;
  for (const list of lists) for (const v of list) if (v != null) m = Math.max(m, Math.abs(v));
  return m;
}

function valueAxis(report: Report, p: ChartPalette, dataMax: number, extra: object = {}): object {
  const scale = axisScale(dataMax, report.format);
  return {
    type: 'value',
    splitLine: { lineStyle: { color: p.grid, width: 1 } },
    axisLabel: { color: p.inkMuted, fontSize: 11, formatter: (v: number) => formatScaled(v, scale) },
    ...extra,
  };
}

function axisTooltip(report: Report, extraRow?: (params: TooltipParam[]) => string): object {
  return {
    trigger: 'axis',
    axisPointer: { type: 'shadow', shadowStyle: { opacity: 0.06 } },
    formatter: (raw: unknown) => {
      const params = raw as TooltipParam[];
      const rows = params
        .filter(x => x.value != null)
        .map(x => `<div style="display:flex;gap:12px;justify-content:space-between"><span>${x.marker}${esc(x.seriesName)}</span><b>${fmt(report, x.value as number)}</b></div>`)
        .join('');
      return `<div style="font-weight:600;margin-bottom:4px">${esc(params[0]?.axisValueLabel)}</div>${rows}${extraRow?.(params) ?? ''}`;
    },
  };
}

function barVsLine(report: Report, p: ChartPalette, compare: CompareMode): ChartOption {
  const [actual, comparison] = report.series;
  const highlight = new Set(report.highlight ?? []);
  return {
    ...base(p),
    legend: legend(p),
    grid: { top: 36, left: 8, right: 8, bottom: 4, containLabel: true },
    tooltip: {
      ...(base(p)['tooltip'] as object),
      ...axisTooltip(report, params => {
        const a = params.find(x => x.seriesName === actual.name)?.value as number | null | undefined;
        const c = params.find(x => x.seriesName === comparison?.name)?.value as number | null | undefined;
        if (a == null || c == null || c === 0) return '';
        const label = compare === 'plan' ? `% ${esc(comparison.name.toLowerCase())}` : 'Tăng trưởng';
        const value = compare === 'plan' ? `${formatValue((a / c) * 100, 'percent', 1, '%')}` : formatSignedPercent((a / c - 1) * 100);
        return `<div style="display:flex;gap:12px;justify-content:space-between;margin-top:4px;padding-top:4px;border-top:1px solid ${p.grid}"><span>${label}</span><b>${value}</b></div>`;
      }),
    },
    xAxis: categoryAxis(report, p),
    yAxis: valueAxis(report, p, maxAbs(actual.data, comparison?.data ?? [])),
    series: [
      {
        name: actual.name,
        type: 'bar',
        color: p.series[0],
        barMaxWidth: 22,
        data: actual.data.map((v, i) => ({
          value: v,
          itemStyle: { color: p.series[0], opacity: highlight.size === 0 || highlight.has(i) ? 1 : DIMMED, borderRadius: [4, 4, 0, 0] },
        })),
      },
      comparison && {
        name: comparison.name,
        type: 'line',
        color: p.compare,
        data: comparison.data,
        symbol: 'circle',
        symbolSize: 6,
        showSymbol: true,
        lineStyle: { color: p.compare, width: 2, type: compare === 'plan' ? 'dashed' : 'solid' },
        itemStyle: { color: p.compare, borderColor: p.surface, borderWidth: 2 },
        z: 3,
      },
    ].filter(Boolean),
  };
}

function lines(report: Report, p: ChartPalette): ChartOption {
  const shown = report.series.filter(s => s.role !== 'table');
  return {
    ...base(p),
    legend: legend(p),
    grid: { top: 36, left: 8, right: 16, bottom: 4, containLabel: true },
    tooltip: { ...(base(p)['tooltip'] as object), ...axisTooltip(report), axisPointer: { type: 'line', lineStyle: { color: p.axis } } },
    xAxis: { ...categoryAxis(report, p), boundaryGap: false },
    yAxis: valueAxis(report, p, maxAbs(...shown.map(s => s.data)), { scale: true }),
    series: shown.map((s, i) => ({
      name: s.name,
      type: 'line',
      color: p.series[i],
      data: s.data,
      symbol: 'circle',
      symbolSize: 8,
      showSymbol: false,
      lineStyle: { width: 2, color: p.series[i] },
      itemStyle: { color: p.series[i], borderColor: p.surface, borderWidth: 2 },
      emphasis: { focus: 'series' },
    })),
  };
}

function stacked(report: Report, p: ChartPalette): ChartOption {
  const parts = report.series.filter(s => s.role === 'part');
  const highlight = new Set(report.highlight ?? []);
  // Trục cột chồng chạy tới tổng của cột, không phải tới phần lớn nhất.
  const totals = report.categories.map((_, j) => parts.reduce((sum, s) => sum + Math.abs(s.data[j] ?? 0), 0));
  return {
    ...base(p),
    legend: legend(p),
    grid: { top: 36, left: 8, right: 8, bottom: 4, containLabel: true },
    tooltip: {
      ...(base(p)['tooltip'] as object),
      ...axisTooltip(report, params => {
        const total = params.reduce((sum, x) => sum + ((x.value as number | null) ?? 0), 0);
        return `<div style="display:flex;gap:12px;justify-content:space-between;margin-top:4px;padding-top:4px;border-top:1px solid ${p.grid}"><span>Tổng</span><b>${fmt(report, total)}</b></div>`;
      }),
    },
    xAxis: categoryAxis(report, p),
    yAxis: valueAxis(report, p, maxAbs(totals)),
    series: parts.map((s, i) => ({
      name: s.name,
      type: 'bar',
      stack: 'total',
      color: p.series[i],
      barMaxWidth: 22,
      data: s.data.map((v, j) => ({
        value: v,
        itemStyle: {
          color: p.series[i],
          opacity: highlight.size === 0 || highlight.has(j) ? 1 : DIMMED,
          borderColor: p.surface,
          borderWidth: 1,
          borderRadius: i === parts.length - 1 ? [4, 4, 0, 0] : 0,
        },
      })),
    })),
  };
}

function hbar(report: Report, p: ChartPalette, direction: Direction | null): ChartOption {
  const actual = report.series.find(s => s.role === 'actual')!;
  // Đường ngưỡng là đường tham chiếu: màu chữ, không dùng màu trạng thái (đỏ chỉ dành cho mục lệch).
  const thresholdLine = {
    target: { color: p.ink, type: 'dashed' },
    warning: { color: p.inkMuted, type: 'dashed' },
    critical: { color: p.ink, type: 'solid' },
  } as const;
  const thresholds = report.thresholds ?? [];
  const bad = badDirection(report, direction);
  const targetRatio = TARGET_ALERT_RATIO[report.id] ?? 1;
  const status = actual.data.map(v => barStatus(v, thresholds, bad, targetRatio));
  const statusText = { warning: p.dark ? '#fbb315' : '#8a5300', critical: p.dark ? '#f47a7a' : '#b42318' };
  const max = Math.max(...actual.data.map(v => v ?? 0), ...(report.thresholds ?? []).map(t => t.value));
  // Đơn vị đếm đã ghi ở phụ đề thẻ → cột số chỉ giữ "%" và "tỷ đ".
  const column = actual.data.map(v => formatValue(v, report.format, report.decimals, report.format === 'number' ? '' : report.unit));
  const categoryAxisBase = { type: 'category', inverse: true, axisTick: { show: false } };
  return {
    ...base(p),
    grid: { top: 4, left: 8, right: 8, bottom: 4, containLabel: true },
    tooltip: {
      ...(base(p)['tooltip'] as object),
      trigger: 'item',
      formatter: (raw: unknown) => {
        const x = raw as TooltipParam;
        const s = status[(x as TooltipParam & { dataIndex: number }).dataIndex];
        return `<div style="font-weight:600;margin-bottom:2px">${esc(x.name)}</div>${fmt(report, x.value as number)}${s ? ` · ${STATUS_WORD[s]}` : ''}`;
      },
    },
    // Trục ngang hẹp: ít vạch để nhãn "20 tỷ" không chạm nhau; giá trị đã ghi ở đầu thanh.
    // Tỷ lệ % dùng thang cố định 0–25–50–75–100 (ECharts tự chọn bước 30 → "90%" dính "100%").
    xAxis: valueAxis(report, p, max, report.format === 'percent' && max <= 100 ? { max: 100, interval: 25 } : { splitNumber: 4 }),
    yAxis: [
      {
        ...categoryAxisBase,
        data: report.categories,
        axisLine: { lineStyle: { color: p.axis } },
        // Mục lệch có thêm chữ trạng thái dưới tên: màu không bao giờ đứng một mình.
        axisLabel: {
          color: p.ink,
          fontSize: 12,
          width: 150,
          overflow: 'truncate',
          formatter: (name: string, i: number) => {
            const s = status[i];
            return s ? `${name}\n{${s}|${STATUS_WORD[s]}}` : name;
          },
          rich: {
            warning: { color: statusText.warning, fontSize: 11, fontWeight: 600, lineHeight: 14 },
            critical: { color: statusText.critical, fontSize: 11, fontWeight: 600, lineHeight: 14 },
          },
        },
      },
      // Cột giá trị thẳng hàng bên phải (trục danh mục thứ 2 chỉ để đặt nhãn, không phải trục giá trị thứ 2):
      // số ở đầu thanh bị đường ngưỡng cắt ngang khi giá trị gần chỉ tiêu, còn cột số thì không.
      {
        ...categoryAxisBase,
        position: 'right',
        data: column,
        axisLine: { show: false },
        axisLabel: { color: p.ink, fontSize: 12, fontWeight: 600 },
      },
    ],
    series: [
      {
        name: actual.name,
        type: 'bar',
        barMaxWidth: 18,
        data: actual.data.map((v, i) => {
          const s = status[i];
          return { value: v, itemStyle: { color: s ? p.status[s] : neutral(p), borderRadius: [0, 4, 4, 0] } };
        }),
        markLine: report.thresholds?.length
          ? {
              silent: true,
              symbol: 'none',
              // Nhãn ngưỡng hiển thị ở chú thích HTML phía trên biểu đồ → không đè lên trục.
              data: report.thresholds.map(t => ({
                xAxis: t.value,
                lineStyle: { ...thresholdLine[t.severity], width: 1.5 },
                label: { show: false },
              })),
            }
          : undefined,
      },
    ],
  };
}

function calendar(report: Report, p: ChartPalette): ChartOption {
  const points = report.calendar ?? [];
  if (points.length === 0) return { ...base(p) };
  const values = points.map(x => x.value);
  const lo = Math.min(...values);
  const hi = Math.max(...values);
  const vertical = points.length <= 100; // tháng/quý: lịch dạng lưới tuần × thứ quen mắt
  return {
    ...base(p),
    tooltip: {
      ...(base(p)['tooltip'] as object),
      formatter: (raw: unknown) => {
        const x = raw as TooltipParam;
        const [date, value] = x.value as [string, number];
        const [y, m, d] = date.split('-');
        return `<div style="font-weight:600;margin-bottom:2px">${esc(`${d}/${m}/${y}`)}</div>${fmt(report, value)}`;
      },
    },
    visualMap: {
      min: lo,
      max: hi,
      calculable: false,
      orient: 'horizontal',
      left: 0,
      bottom: 0,
      itemWidth: 10,
      itemHeight: 120,
      text: ['Cao', 'Thấp'],
      textStyle: { color: p.inkMuted, fontSize: 11 },
      inRange: { color: p.sequential },
    },
    calendar: {
      orient: vertical ? 'vertical' : 'horizontal',
      range: [points[0].date, points[points.length - 1].date],
      top: vertical ? 28 : 24,
      left: vertical ? 36 : 40,
      right: vertical ? 8 : 8,
      bottom: 40,
      cellSize: vertical ? ['auto', 'auto'] : ['auto', 14],
      splitLine: { show: false },
      itemStyle: { borderColor: p.surface, borderWidth: 2, color: p.grid },
      dayLabel: { firstDay: 1, nameMap: ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'], color: p.inkMuted, fontSize: 11 },
      monthLabel: { nameMap: ['Th1', 'Th2', 'Th3', 'Th4', 'Th5', 'Th6', 'Th7', 'Th8', 'Th9', 'Th10', 'Th11', 'Th12'], color: p.inkMuted, fontSize: 11 },
      yearLabel: { show: false },
    },
    series: [
      {
        type: 'heatmap',
        coordinateSystem: 'calendar',
        data: points.map(x => [x.date, x.value]),
        // Lịch tháng/quý: ghi số ngày trong ô; chữ trắng trên ô đậm, chữ tối trên ô nhạt.
        label: {
          show: vertical,
          fontSize: 11,
          formatter: (x: { value: [string, number] }) => {
            const [date, value] = x.value;
            const t = (value - lo) / (hi - lo || 1);
            const darkCell = p.dark ? t < 0.5 : t > 0.5;
            return `{${darkCell ? 'on' : 'off'}|${Number(date.slice(8))}}`;
          },
          rich: { on: { color: '#ffffff', fontSize: 11 }, off: { color: '#191919', fontSize: 11 } },
        },
      },
    ],
  };
}

/**
 * Cầu lợi nhuận dạng thanh ngang: đọc từ trên xuống như báo cáo kết quả kinh doanh, nhãn dài không bị dính.
 * Mỗi cột là đoạn [min(đầu, cuối), max(đầu, cuối)]: phần đế trong suốt tới min, phần thân dài |cuối − đầu|. Hai series
 * xếp chồng bằng stackStrategy "all" để đế âm cộng được với thân dương; mặc định "samesign" vẽ mọi cột từ 0 khi lỗ.
 */
function waterfall(report: Report, p: ChartPalette, compare: CompareMode): ChartOption {
  const values = report.series[0].data.map(v => v ?? 0);
  const scale = axisScale(maxAbs(values), report.format);
  const last = values.length - 1;
  // Cầu lợi nhuận: cột giữa tô theo tác động lên lợi nhuận (tốt xanh, xấu đỏ). Cơ cấu thì toàn xám (P1-3).
  const bridge = report.id === BRIDGE_ID;
  const ends = (i: number) => i === 0 || i === last;
  let running = 0;
  const bases: number[] = [];
  const bars: { value: number; itemStyle: object }[] = [];
  values.forEach((v, i) => {
    const from = ends(i) ? 0 : running;
    const to = ends(i) ? v : running + v;
    running = to;
    bases.push(Math.min(from, to));
    if (ends(i)) {
      // Mốc so của cầu (KH tô viền theo IBCS, cùng kỳ xám nhạt); thực hiện và tổng của cơ cấu xám đậm.
      const plan = bridge && i === 0 && compare === 'plan';
      const color = bridge && i === 0 ? (plan ? p.surface : neutral(p)) : p.inkMuted;
      // Cột âm (lỗ) chạy từ 0 sang trái: bo góc ở đầu bên trái.
      const radius = v < 0 ? [4, 0, 0, 4] : [0, 4, 4, 0];
      bars.push({ value: Math.abs(v), itemStyle: { color, borderColor: plan ? p.inkMuted : undefined, borderWidth: plan ? 1.5 : 0, borderRadius: radius } });
    } else {
      const effect = bridgeEffect(v);
      const color = bridge && effect !== 'none' ? (effect === 'up' ? p.status.good : p.status.critical) : neutral(p);
      bars.push({ value: Math.abs(v), itemStyle: { color, borderRadius: 2 } });
    }
  });
  return {
    ...base(p),
    grid: { top: 4, left: 8, right: 64, bottom: 4, containLabel: true },
    tooltip: {
      ...(base(p)['tooltip'] as object),
      trigger: 'item',
      formatter: (raw: unknown) => {
        const x = raw as TooltipParam & { dataIndex: number };
        const v = values[x.dataIndex];
        if (bridge) {
          const effect = ends(x.dataIndex) ? 'none' : bridgeEffect(v);
          const effectText = effect === 'up' ? ' · tăng lợi nhuận' : effect === 'down' ? ' · giảm lợi nhuận' : '';
          const sign = effect === 'up' ? '+' : effect === 'down' || (ends(x.dataIndex) && v < 0) ? '−' : '';
          return `<div style="font-weight:600;margin-bottom:2px">${esc(x.name)}</div>${sign}${fmt(report, Math.abs(v))}${effectText}`;
        }
        const share = values[0] ? ` · ${formatValue((Math.abs(v) / values[0]) * 100, 'percent', 1, '%')} doanh thu` : '';
        return `<div style="font-weight:600;margin-bottom:2px">${esc(x.name)}</div>${v < 0 ? '−' : ''}${fmt(report, Math.abs(v))}${share}`;
      },
    },
    xAxis: valueAxis(report, p, maxAbs(values), { splitNumber: 4 }),
    yAxis: {
      type: 'category',
      inverse: true,
      data: report.categories,
      // Giữ trục danh mục ở mép trái khi có giá trị âm (mặc định nằm tại 0 và đè lên cột lỗ).
      axisLine: { onZero: false, lineStyle: { color: p.axis } },
      axisTick: { show: false },
      axisLabel: { color: p.ink, fontSize: 12 },
    },
    series: [
      { type: 'bar', stack: 'wf', stackStrategy: 'all', silent: true, data: bases, itemStyle: { color: 'transparent' }, tooltip: { show: false } },
      {
        type: 'bar',
        stack: 'wf',
        stackStrategy: 'all',
        barMaxWidth: 20,
        data: bars,
        label: {
          show: true,
          position: 'right',
          color: p.ink,
          fontSize: 12,
          // Cùng đơn vị với trục, 1 chữ số thập phân: "70,4 tỷ", "−0,9 tỷ" — không lẫn "900 tr".
          formatter: (x: { dataIndex: number }) => {
            const v = values[x.dataIndex];
            if (!bridge) return formatScaled(v, scale, 1);
            // Cầu: số theo contract mục 11 để khớp ô KPI ("+1,50 tỷ", "27,5 tỷ", lỗ "−1,23 tỷ").
            const effect = ends(x.dataIndex) ? 'none' : bridgeEffect(v);
            const sign = effect === 'up' ? '+' : effect === 'down' || (ends(x.dataIndex) && v < 0) ? '−' : '';
            return sign + formatShort(Math.abs(v), 'currency', 1);
          },
        },
      },
    ],
  };
}
