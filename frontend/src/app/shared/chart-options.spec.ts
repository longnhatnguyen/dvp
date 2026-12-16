// Cầu lợi nhuận (P1-1). Chạy bằng esbuild + node:test.
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { formatShort } from '../core/format';
import { Dashboard, KpiValue } from '../core/models';
import { buildProfitBridge } from './chart-options';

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
