// Cầu lợi nhuận (P1-1). Chạy bằng esbuild + node:test.
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { formatShort } from '../core/format';
import { Dashboard, KpiValue, Report } from '../core/models';
import { ChartPalette } from '../core/theme';
import { buildChartOption, buildProfitBridge } from './chart-options';

function k(code: string, value: number, target: number, previous: number): KpiValue {
  return {
    code, name: code, unit: 'VND', format: 'currency', decimals: 1, direction: code === 'cost' ? 'LowerBetter' : 'HigherBetter',
    value, target, targetLabel: 'Kế hoạch', previous, status: 'none', sparkline: [], sparklineLabels: [], formula: '', tab: 'finance',
  };
}

// Số liệu thật, Tài chính tháng 11/2026.
const KPIS = [
  k('revenue', 70434469690.9785, 68938166098.6301, 63283136568.1016),
  k('cost', 43967179994.6316, 41449705457.4639, 38655773198.857),
  k('profit', 26467289696.3469, 27488460641.1662, 24627363369.2447),
];

function dash(compare: 'plan' | 'yoy', kpis = KPIS): Dashboard {
  return {
    tab: 'finance', compare, compareLabel: '', dataAsOf: '2026-11-30', simulated: true, kpis, reports: [], alerts: [],
    period: { type: 'month', year: 2026, index: 11, label: 'Tháng 11/2026', start: '2026-11-01', end: '2026-11-30', partial: false },
  };
}

const label = (v: number) => formatShort(Math.abs(v), 'currency', 1);

test('11/2026 so với KH: KH 27,5 tỷ, doanh thu +1,50 tỷ, chi phí −2,52 tỷ, TH 26,5 tỷ', () => {
  const r = buildProfitBridge(dash('plan'))!;
  const v = r.series[0].data as number[];
  assert.deepEqual(r.categories, ['LN kế hoạch', 'Doanh thu', 'Chi phí', 'LN thực hiện']);
  assert.deepEqual(v.map(label), ['27,5 tỷ', '1,50 tỷ', '2,52 tỷ', '26,5 tỷ']);
  assert.ok(v[1] > 0 && v[2] < 0);
  // Tổng các cột giữa bằng TH − KH, sai số tối đa 0,1 tỷ.
  assert.ok(Math.abs(v[0] + v[1] + v[2] - v[3]) <= 1e8);
});

test('so với cùng kỳ dùng số năm trước', () => {
  const r = buildProfitBridge(dash('yoy'))!;
  assert.equal(r.categories[0], 'LN cùng kỳ 2025');
  assert.deepEqual((r.series[0].data as number[]).map(label), ['24,6 tỷ', '7,15 tỷ', '5,31 tỷ', '26,5 tỷ']);
});

test('lệch quá 0,1 tỷ giữa doanh thu − chi phí và lợi nhuận thì thêm cột Khác', () => {
  const kpis = KPIS.map(x => (x.code === 'profit' ? { ...x, value: x.value! - 3e8 } : x));
  const r = buildProfitBridge(dash('plan', kpis))!;
  assert.deepEqual(r.categories, ['LN kế hoạch', 'Doanh thu', 'Chi phí', 'Khác', 'LN thực hiện']);
  const v = r.series[0].data as number[];
  assert.ok(Math.abs(v[0] + v[1] + v[2] + v[3] - v[4]) < 1);
});

test('thiếu chỉ tiêu thì không dựng cầu', () => {
  assert.equal(buildProfitBridge(dash('plan', KPIS.slice(0, 2))), null);
});

// ===== Hình học của cầu lợi nhuận khi lỗ hoặc đường chạy cắt qua 0 (I-1) =====

const P: ChartPalette = {
  dark: false, surface: '#ffffff', ink: '#191919', inkMuted: '#5f6368', grid: '#e7e7e7', axis: '#c2c2c2',
  series: ['#257de0', '#f47230'], compare: '#5f6368',
  status: { good: '#0aac23', warning: '#fbb315', critical: '#dc3c3d' },
  positive: '#257de0', negative: '#ec4647', total: '#0f4a96', sequential: [],
};

interface Bar { value: number; itemStyle: { color: string } }
interface BarSeries { stack: string; stackStrategy?: string; data: (number | Bar)[]; label?: { formatter: (x: { dataIndex: number }) => string } }

function waterfallParts(r: Report) {
  const o = buildChartOption(r, P, 'plan') as unknown as { series: BarSeries[]; tooltip: { formatter: (x: unknown) => string } };
  const [baseSeries, body] = o.series;
  const bases = baseSeries.data.map(x => (typeof x === 'number' ? x : x.value));
  const bodies = body.data as Bar[];
  return {
    baseSeries, body, tooltip: o.tooltip,
    segments: bodies.map((b, i) => [bases[i], bases[i] + b.value] as const),
    labels: bodies.map((_, i) => body.label!.formatter({ dataIndex: i })),
    colors: bodies.map(b => b.itemStyle.color),
  };
}

/** KH lãi 2 tỷ, doanh thu hụt 5 tỷ, chi phí tiết kiệm 1,77 tỷ, thực hiện lỗ 1,23 tỷ. */
function lossKpis(dRevenue = -5e9, dCostSaved = 1.77e9): KpiValue[] {
  return [
    k('revenue', 60e9 + dRevenue, 60e9, 0),
    k('cost', 58e9 - dCostSaved, 58e9, 0),
    k('profit', 2e9 + dRevenue + dCostSaved, 2e9, 0),
  ];
}

const near = (a: number, b: number) => Math.abs(a - b) < 1;

test('cầu khi lỗ: dữ liệu [2 tỷ, −5 tỷ, +1,77 tỷ, −1,23 tỷ]', () => {
  const r = buildProfitBridge(dash('plan', lossKpis()))!;
  const v = r.series[0].data as number[];
  assert.ok(near(v[0], 2e9) && near(v[1], -5e9) && near(v[2], 1.77e9) && near(v[3], -1.23e9));
  const w = waterfallParts(r);
  // Nhãn giữ dấu: lỗ 1,23 tỷ ghi "−1,23 tỷ".
  assert.deepEqual(w.labels, ['2,00 tỷ', '−5,00 tỷ', '+1,77 tỷ', '−1,23 tỷ']);
  // Mỗi cột là đoạn [đầu, cuối] đúng toạ độ, kể cả khi đi qua 0.
  const expected: [number, number][] = [[0, 2e9], [-3e9, 2e9], [-3e9, -1.23e9], [-1.23e9, 0]];
  w.segments.forEach(([lo, hi], i) => {
    assert.ok(near(lo, expected[i][0]) && near(hi, expected[i][1]), `cột ${i}: [${lo}, ${hi}]`);
  });
  // Base âm phải cộng với thân dương (stackStrategy mặc định "samesign" sẽ vẽ mọi cột từ 0).
  assert.equal(w.baseSeries.stackStrategy, 'all');
  assert.equal(w.body.stackStrategy, 'all');
  assert.equal(w.colors[1], P.status.critical);
  assert.equal(w.colors[2], P.status.good);
});

test('cầu: cột chênh bằng 0 không ghi tăng lợi nhuận và không tô xanh', () => {
  const r = buildProfitBridge(dash('plan', lossKpis(0, 1.77e9)))!;
  const w = waterfallParts(r);
  assert.equal(w.labels[1], '0 đ');
  assert.notEqual(w.colors[1], P.status.good);
  assert.notEqual(w.colors[1], P.status.critical);
  const tip = w.tooltip.formatter({ dataIndex: 1, name: 'Doanh thu', value: 0 });
  assert.ok(!/tăng lợi nhuận|giảm lợi nhuận/.test(tip), tip);
});

// ===== Trạng thái cột thanh ngang khớp ngưỡng backend (I-2) =====

function hbarReport(id: string, kpiCode: string, unit: string, format: 'percent' | 'number', data: number[], thresholds: Report['thresholds']): Report {
  return {
    id, title: id, subtitle: null, kind: 'hbar', unit, format, decimals: 1, kpiCode,
    categories: data.map((_, i) => `Mục ${i + 1}`), series: [{ name: 'Giá trị', role: 'actual', data }], thresholds,
  } as Report;
}

function barColors(r: Report, direction: 'HigherBetter' | 'LowerBetter') {
  const o = buildChartOption(r, P, 'plan', direction) as unknown as { series: { data: Bar[] }[] };
  return o.series[0].data.map(b => b.itemStyle.color);
}

test('khu bãi: so ngưỡng trên số thô, 85,04% là nghiêm trọng như cảnh báo của API', () => {
  const r = hbarReport('op_yard', 'yard_occupancy', '%', 'percent', [85.04, 85, 75, 60], [
    { label: 'Ngưỡng tối ưu 70%', value: 70, severity: 'warning' },
    { label: 'Quá tải 85%', value: 85, severity: 'critical' },
  ]);
  assert.deepEqual(barColors(r, 'LowerBetter').map(c => (c === P.status.critical ? 'critical' : c === P.status.warning ? 'warning' : 'none')),
    ['critical', 'warning', 'warning', 'none']);
});

test('cẩu: chỉ "Cần theo dõi" khi dưới 0,9 × chỉ tiêu như cảnh báo của API', () => {
  const t = 26;
  const r = hbarReport('op_cranes', 'gcr', 'moves/giờ', 'number', [t * 0.95, t * 0.9, t * 0.9 - 0.01, 30], [
    { label: 'Chỉ tiêu 26', value: t, severity: 'target' },
  ]);
  assert.deepEqual(barColors(r, 'HigherBetter').map(c => (c === P.status.warning ? 'warning' : c === P.status.critical ? 'critical' : 'none')),
    ['none', 'none', 'warning', 'none']);
});
