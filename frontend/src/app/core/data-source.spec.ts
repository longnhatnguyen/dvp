import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import { canExport, exportSourceText, lastSyncText, periodIsEmpty } from './data-source';
import type { KpiValue, Report } from './models';

const kpi = (over: Partial<KpiValue>): KpiValue => ({
  code: 'teu', name: 'Sản lượng', unit: 'TEU', format: 'number', decimals: 0, direction: 'HigherBetter', value: 100, target: 120,
  targetLabel: 'Kế hoạch', previous: 90, status: 'warning', sparkline: [], sparklineLabels: [], formula: '', tab: 'throughput',
  source: 'tos', targetSource: 'mock', ...over,
});

const report = (over: Partial<Report>): Report => ({
  id: 'tp_monthly', title: 'Sản lượng theo tháng', subtitle: null, kind: 'bar-vs-line', unit: 'TEU', format: 'number', decimals: 0,
  categories: ['T1'], series: [{ name: 'Thực hiện', role: 'actual', data: [1] }, { name: 'Kế hoạch', role: 'compare', data: [2] }],
  kpiCode: 'teu', source: 'tos', ...over,
});

describe('lastSyncText', () => {
  test('chưa đồng bộ lần nào ghi rõ', () => {
    assert.equal(lastSyncText(null), 'Chưa đồng bộ');
    assert.equal(lastSyncText(undefined), 'Chưa đồng bộ');
  });
  test('giờ UTC hiện theo giờ Việt Nam', () => {
    assert.equal(lastSyncText('2026-12-17T08:05:00Z'), 'Cập nhật lúc 17/12/2026 15:05');
    assert.equal(lastSyncText('2026-12-31T17:30:00Z'), 'Cập nhật lúc 01/01/2027 00:30');
  });
});

describe('periodIsEmpty: kỳ chưa có số (API trả 200 rỗng)', () => {
  test('mọi KPI null và mọi báo cáo trống', () => {
    const empty = report({ series: [{ name: 'Thực hiện', role: 'actual', data: [null] }] });
    assert.equal(periodIsEmpty({ kpis: [kpi({ value: null })], reports: [empty, report({ kind: 'calendar', calendar: [] })] }), true);
  });
  test('còn một số bất kỳ thì không rỗng', () => {
    assert.equal(periodIsEmpty({ kpis: [kpi({ value: null })], reports: [report({})] }), false);
    assert.equal(periodIsEmpty({ kpis: [kpi({})], reports: [] }), false);
  });
});

test('dòng nguồn số liệu của file Excel', () => {
  assert.equal(exportSourceText({ dataAsOf: '2026-12-17', lastSyncAt: '2026-12-17T08:05:00Z' }),
    'Hệ thống TOS · số liệu đến 17/12/2026 · đồng bộ lúc 17/12/2026 15:05');
  assert.equal(exportSourceText({ dataAsOf: '2026-12-17', lastSyncAt: null }), 'Hệ thống TOS · số liệu đến 17/12/2026 · chưa đồng bộ');
});

describe('canExport: nút tải Excel theo report.actions (contract v1.9 mục 8)', () => {
  test('có "export": hiện', () => {
    assert.equal(canExport({ actions: ['view', 'export'] }), true);
  });
  test('chỉ "view" hoặc mảng rỗng: ẩn', () => {
    assert.equal(canExport({ actions: ['view'] }), false);
    assert.equal(canExport({ actions: [] }), false);
  });
  test('API cũ: null hoặc thiếu trường thì hiện như trước', () => {
    assert.equal(canExport({ actions: null }), true);
    assert.equal(canExport({}), true);
  });
});
