// Biểu đồ theo loại báo cáo. Chạy bằng esbuild + node:test.
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { Report } from '../core/models';
import { ChartPalette } from '../core/theme';
import { buildChartOption } from './chart-options';

const P: ChartPalette = {
  dark: false, surface: '#ffffff', ink: '#191919', inkMuted: '#5f6368', grid: '#e7e7e7', axis: '#c2c2c2',
  series: ['#257de0', '#f47230'], compare: '#5f6368',
  status: { good: '#0aac23', warning: '#fbb315', critical: '#dc3c3d' },
  positive: '#257de0', negative: '#ec4647', total: '#0f4a96', sequential: [],
};

interface Bar { value: number; itemStyle: { color: string } }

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
