import { axisScale, formatNumber, formatScaled, formatSignedPercent, formatValue } from '../core/format';
import { Direction, Report, Threshold } from '../core/models';
import { ChartPalette } from '../core/theme';
import { ChartOption } from './echart';
import { axisUnit, barLineSeries, missingIndices, runs } from './report-rules';

interface TooltipParam {
  seriesName: string;
  value: number | null | [string, number];
  marker: string;
  axisValueLabel?: string;
  name: string;
  data?: unknown;
}

export const FONT = '"Inter Variable", system-ui, -apple-system, "Segoe UI", sans-serif';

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

/** Màu `color` pha với nền theo tỷ lệ `w` (0–1), ra màu đặc: nhạt đi mà không làm mờ nhãn số. */
function tint(color: string, p: ChartPalette, w: number): string {
  const hex = (c: string) => [1, 3, 5].map(i => parseInt(c.slice(i, i + 2), 16));
  if (!/^#[0-9a-f]{6}$/i.test(color) || !/^#[0-9a-f]{6}$/i.test(p.surface)) return color;
  const [a, b] = [hex(color), hex(p.surface)];
  return '#' + a.map((x, i) => Math.round(x * w + b[i] * (1 - w)).toString(16).padStart(2, '0')).join('');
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
  const limit = (t: Threshold) => ((t.severity ?? 'target') === 'target' ? t.value * targetRatio : t.value);
  const beyond = (t: Threshold) => (bad === 'up' ? v > limit(t) : v < limit(t));
  if (thresholds.some(t => t.severity === 'critical' && beyond(t))) return 'critical';
  if (thresholds.some(t => t.severity !== 'critical' && beyond(t))) return 'warning';
  return null;
}

/** Dựng option ECharts theo loại báo cáo. Mọi biểu đồ dùng 1 trục giá trị duy nhất. */
export function buildChartOption(report: Report, p: ChartPalette, direction: Direction | null = null): ChartOption | null {
  switch (report.kind) {
    case 'bar-vs-line': return barVsLine(report, p);
    case 'line': return lines(report, p);
    case 'stacked-bar': return stacked(report, p);
    case 'hbar': return hbar(report, p, direction);
    case 'calendar': return calendar(report, p);
    case 'plan-vs-actual': return planVsActual(report, p);
    case 'bar': return bars(report, p);
    // `donut` nhiều mục vẽ bằng thanh xếp hạng (ReportRank), `gauge` bằng thanh lấp đầy (ReportMeter): báo cáo UX mục 4.
    case 'donut': return donut(report, p);
    default: return null;
  }
}

/** Vành khuyên cho tỷ trọng ít phần (v1.30): chú giải bên phải ghi tên và %, tổng ở giữa. Lát cách nhau 2px. */
function donut(report: Report, p: ChartPalette): ChartOption {
  const data = (report.series.find(s => s.role === 'actual') ?? report.series[0])?.data ?? [];
  const total = data.reduce<number>((t, v) => t + (v ?? 0), 0);
  const share = (v: number) => `${formatValue(total ? (v / total) * 100 : 0, 'percent', 1, '%')}`;
  const items = report.categories.map((name, i) => ({ name, value: data[i] ?? 0 }));
  return {
    ...base(p),
    tooltip: {
      ...(base(p)['tooltip'] as object),
      trigger: 'item',
      formatter: (x: { name: string; value: number }) => `<div style="font-weight:600">${esc(x.name)}</div>${fmt(report, x.value)} · ${share(x.value)}`,
    },
    legend: {
      orient: 'vertical', left: 'center', bottom: 0, itemWidth: 10, itemHeight: 10, itemGap: 10, icon: 'roundRect',
      textStyle: { color: p.ink, fontSize: 12, fontFamily: FONT },
      formatter: (name: string) => `${name}  ${share(items.find(i => i.name === name)?.value ?? 0)}`,
    },
    title: {
      text: formatNumber(total), subtext: report.unit, left: '49.5%', top: '28%', textAlign: 'center', itemGap: 2,
      textStyle: { color: p.ink, fontSize: 20, fontWeight: 600, fontFamily: FONT }, subtextStyle: { color: p.inkMuted, fontSize: 11, fontFamily: FONT },
    },
    series: [{
      type: 'pie', radius: ['44%', '64%'], center: ['50%', '35%'], label: { show: false },
      itemStyle: { borderColor: p.surface, borderWidth: 2 },
      data: items.map((x, i) => ({ ...x, itemStyle: { color: i === items.length - 1 && /^khác/i.test(x.name) ? p.compare : p.series[i] } })),
    }],
  };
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

/**
 * Dải nền xám ở các tháng không có số liệu (API trả null): người xem không đọc nhầm thành tháng bằng 0.
 * Dải từ 2 tháng trở lên ghi chữ; mọi tháng thiếu đều được nêu tên ở ghi chú dưới biểu đồ (report-card).
 */
function missingArea(report: Report, p: ChartPalette): object | undefined {
  const idx = missingIndices(report);
  if (idx.length === 0) return undefined;
  return {
    silent: true,
    itemStyle: { color: p.grid, opacity: p.dark ? 0.5 : 0.7 },
    label: { show: false },
    data: runs(idx).map(([a, b]) => [
      {
        xAxis: report.categories[a],
        label: b > a ? { show: true, position: 'insideTop', distance: 8, formatter: 'Không có\nsố liệu', color: p.inkMuted, fontSize: 10, lineHeight: 13 } : undefined,
      },
      { xAxis: report.categories[b] },
    ]),
  };
}

/**
 * Vạch dọc nét đứt ở kỳ đang xem (đúng 1 ô `highlight`, vd ngày 17/12 trên trục ngày của tháng 12),
 * để người xem thấy "đang ở đâu" kể cả khi ô đó bằng 0 hoặc chưa có cột.
 */
export function currentMark(report: Report, p: ChartPalette): object | undefined {
  const h = report.highlight ?? [];
  if (h.length !== 1 || report.categories[h[0]] == null) return undefined;
  const cat = report.categories[h[0]];
  return {
    silent: true,
    symbol: ['none', 'none'],
    lineStyle: { color: p.ink, type: 'dashed', width: 1, opacity: 0.55 },
    label: { show: true, position: 'end', formatter: cat, color: p.ink, fontSize: 11, fontWeight: 600 },
    data: [{ xAxis: cat }],
  };
}

/** Dòng tooltip cho tháng không có số liệu. */
function missingRow(report: Report, params: TooltipParam[]): string {
  const i = (params[0] as TooltipParam & { dataIndex?: number })?.dataIndex;
  return i != null && missingIndices(report).includes(i) ? `<div style="margin-top:2px;opacity:.75">Không có số liệu ${axisUnit(report)} này</div>` : '';
}

/** Cột thực hiện + đường so sánh. Tên đường lấy từ `series[role=compare].name` của API ("Năm 2025", "Kỳ trước …"). */
function barVsLine(report: Report, p: ChartPalette): ChartOption {
  const { actual, comparison } = barLineSeries(report);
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
        if (a == null || c == null || c === 0) return missingRow(report, params);
        return `<div style="display:flex;gap:12px;justify-content:space-between;margin-top:4px;padding-top:4px;border-top:1px solid ${p.grid}"><span>Tăng trưởng</span><b>${formatSignedPercent((a / c - 1) * 100)}</b></div>`;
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
        markArea: missingArea(report, p),
        markLine: currentMark(report, p),
      },
      comparison && {
        name: comparison.name,
        type: 'line',
        color: p.compare,
        data: comparison.data,
        symbol: 'circle',
        symbolSize: 6,
        showSymbol: true,
        lineStyle: { color: p.compare, width: 2, type: 'solid' },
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
        if (params.every(x => x.value == null)) return missingRow(report, params);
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
      markArea: i === 0 ? missingArea(report, p) : undefined,
      markLine: i === 0 ? currentMark(report, p) : undefined,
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
                lineStyle: { ...thresholdLine[t.severity ?? 'target'], width: 1.5 },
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
  const vertical = points.length <= 45; // tháng: lưới tuần × thứ quen mắt; quý nằm ngang cho ô đủ cao
  const dayNumbers = points.length <= 100;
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
      textStyle: { color: p.inkMuted, fontSize: 11, fontFamily: FONT },
      inRange: { color: p.sequential },
    },
    calendar: {
      orient: vertical ? 'vertical' : 'horizontal',
      range: [points[0].date, points[points.length - 1].date],
      top: vertical ? 28 : 24,
      left: vertical ? 36 : 40,
      right: vertical ? 8 : 8,
      bottom: 40,
      cellSize: dayNumbers ? ['auto', 'auto'] : ['auto', 14],
      splitLine: { show: false },
      itemStyle: { borderColor: p.surface, borderWidth: 2, color: p.grid },
      dayLabel: { firstDay: 1, nameMap: ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'], color: p.inkMuted, fontSize: 11, fontFamily: FONT },
      monthLabel: { nameMap: ['Th1', 'Th2', 'Th3', 'Th4', 'Th5', 'Th6', 'Th7', 'Th8', 'Th9', 'Th10', 'Th11', 'Th12'], color: p.inkMuted, fontSize: 11, fontFamily: FONT },
      yearLabel: { show: false },
    },
    series: [
      {
        type: 'heatmap',
        coordinateSystem: 'calendar',
        data: points.map(x => [x.date, x.value]),
        // Lịch tháng/quý: ghi số ngày trong ô; chữ trắng trên ô đậm, chữ tối trên ô nhạt.
        label: {
          show: dayNumbers,
          fontFamily: FONT,
          fontSize: 12,
          formatter: (x: { value: [string, number] }) => {
            const [date, value] = x.value;
            const t = (value - lo) / (hi - lo || 1);
            const darkCell = p.dark ? t < 0.5 : t > 0.5;
            return `{${darkCell ? 'on' : 'off'}|${Number(date.slice(8))}}`;
          },
          rich: { on: { color: '#ffffff', fontSize: 12, fontWeight: 500, fontFamily: FONT }, off: { color: '#191919', fontSize: 12, fontWeight: 500, fontFamily: FONT } },
        },
      },
    ],
  };
}

/**
 * Thực tế và kế hoạch (contract v1.19 mục 20.3): cột thực tế (màu series 1) cạnh cột kế hoạch (xám), một trục.
 * % hoàn thành (`role = ratio`) không vẽ trên trục thứ hai (dataviz: không dùng 2 trục giá trị): ghi trong tooltip,
 * bảng số và ô KPI "% hoàn thành". Tháng chưa nhập kế hoạch: không có cột kế hoạch, không vẽ 0 giả.
 */
function planVsActual(report: Report, p: ChartPalette): ChartOption {
  const actual = report.series.find(s => s.role === 'actual') ?? report.series[0];
  const plan = report.series.find(s => s.role === 'plan');
  const ratio = report.series.find(s => s.role === 'ratio');
  const highlight = new Set(report.highlight ?? []);
  const planColor = neutral(p);
  return {
    ...base(p),
    legend: legend(p),
    grid: { top: 36, left: 8, right: 8, bottom: 4, containLabel: true },
    tooltip: {
      ...(base(p)['tooltip'] as object),
      ...axisTooltip(report, params => {
        const i = (params[0] as TooltipParam & { dataIndex?: number })?.dataIndex;
        const r = i == null ? null : ratio?.data[i];
        const pl = i == null ? null : plan?.data[i];
        const line = (label: string, value: string) =>
          `<div style="display:flex;gap:12px;justify-content:space-between;margin-top:4px;padding-top:4px;border-top:1px solid ${p.grid}"><span>${label}</span><b>${value}</b></div>`;
        if (plan && pl == null && i != null && actual.data[i] != null) return line('Kế hoạch', 'Chưa nhập');
        return r == null ? missingRow(report, params) : line(esc(ratio?.name ?? '% hoàn thành'), formatValue(r, 'percent', ratio?.decimals ?? 1, '%'));
      }),
    },
    xAxis: categoryAxis(report, p),
    yAxis: valueAxis(report, p, maxAbs(actual.data, plan?.data ?? [])),
    series: [
      {
        name: actual.name,
        type: 'bar',
        color: p.series[0],
        barMaxWidth: 22,
        barGap: '12%',
        data: actual.data.map((v, i) => ({
          value: v,
          itemStyle: { color: p.series[0], opacity: highlight.size === 0 || highlight.has(i) ? 1 : DIMMED, borderRadius: [4, 4, 0, 0] },
        })),
        markArea: missingArea(report, p),
        markLine: currentMark(report, p),
      },
      plan && {
        name: plan.name,
        type: 'bar',
        color: planColor,
        barMaxWidth: 22,
        data: plan.data.map(v => ({ value: v, itemStyle: { color: planColor, borderRadius: [4, 4, 0, 0] } })),
      },
    ].filter(Boolean),
  };
}

/**
 * Cột dọc theo hạng mục (Nhập/Xuất/Bình quân; Hiện tại/BQ tuần…), một màu, số ghi trên đầu cột (≤ 5 cột).
 * `thresholds` là đường định mức nét đứt màu chữ; tên đường ở chú thích HTML phía trên (report-card).
 * Cột đầu là "Hiện tại" khi có `highlight`; các cột khác nhạt đi.
 */
function bars(report: Report, p: ChartPalette): ChartOption {
  const actual = report.series.find(s => s.role === 'actual') ?? report.series[0];
  const highlight = new Set(report.highlight ?? []);
  const thresholds = report.thresholds ?? [];
  const max = Math.max(maxAbs(actual.data), ...thresholds.map(t => t.value));
  const compare = /^(opc|opr)_now_compare/.test(report.id);
  return {
    ...base(p),
    grid: { top: 24, left: 8, right: 8, bottom: 4, containLabel: true },
    tooltip: {
      ...(base(p)['tooltip'] as object),
      trigger: 'item',
      formatter: (raw: unknown) => {
        const x = raw as TooltipParam;
        const norm = thresholds[0];
        if ((x.data as { missing?: boolean } | undefined)?.missing) return `<div style="font-weight:600;margin-bottom:2px">${esc(x.name)}</div>Chưa có số`;
        const ref = norm ? `<div style="margin-top:2px;opacity:.8">${esc(norm.label)}: ${fmt(report, norm.value)}</div>` : '';
        return `<div style="font-weight:600;margin-bottom:2px">${esc(x.name)}</div>${fmt(report, x.value as number)}${ref}`;
      },
    },
    xAxis: categoryAxis(report, p),
    yAxis: valueAxis(report, p, max),
    series: [
      {
        name: actual.name,
        type: 'bar',
        barMaxWidth: 48,
        label: {
          show: true,
          position: 'top',
          color: p.ink,
          fontSize: 12,
          fontWeight: 600,
          formatter: (x: { value: number | null; data?: { missing?: boolean } }) =>
            x.data?.missing ? 'Chưa có số' : x.value == null ? '—' : formatValue(x.value, report.format, report.decimals, ''),
        },
        // Thẻ so sánh (20.4): cột Hiện tại màu nhấn, các cột bình quân xám nhạt; ô thiếu số ghi "Chưa có số" ở chân cột.
        data: actual.data.map((v, i) =>
          compare && v == null
            ? { value: 0, missing: true, itemStyle: { color: 'transparent' }, label: { color: p.inkMuted, fontWeight: 400, fontSize: 11 } }
            : {
                value: v,
                itemStyle: compare
                  ? { color: i === 0 ? p.series[0] : tint(p.series[0], p, 0.45), borderRadius: [4, 4, 0, 0] }
                  : { color: p.series[0], opacity: highlight.size === 0 || highlight.has(i) ? 1 : 0.55, borderRadius: [4, 4, 0, 0] },
                ...(compare && i > 0 ? { label: { color: p.ink, fontWeight: 400 } } : {}),
              },
        ),
        markLine: thresholds.length
          ? {
              silent: true,
              symbol: 'none',
              data: thresholds.map(t => ({ yAxis: t.value, lineStyle: { color: p.ink, type: 'dashed', width: 1.5 }, label: { show: false } })),
            }
          : undefined,
      },
    ],
  };
}
