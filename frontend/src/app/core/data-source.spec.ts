import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import { alertMockLabel, kpiMockLabel, lastSyncText, mockMode, periodIsEmpty, planIsMockForTos, reportMockLabel } from './data-source';
import type { Alert, KpiValue, Report } from './models';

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

describe('mockMode: nhãn ở tiêu đề trang', () => {
  test('mọi khối mock: "all" (một nhãn ở tiêu đề, không gắn từng khối)', () => {
    assert.equal(mockMode({ kpis: [kpi({ source: 'mock' })], reports: [report({ source: 'mock' })] }), 'all');
  });
  test('trộn TOS với mock: "some"', () => {
    assert.equal(mockMode({ kpis: [kpi({}), kpi({ code: 'gcr', source: 'mock' })], reports: [] }), 'some');
  });
  test('mọi số thực hiện là TOS nhưng kế hoạch mock: vẫn "some", để gắn "KH mock"', () => {
    assert.equal(mockMode({ kpis: [kpi({})], reports: [report({})] }), 'some');
  });
  test('toàn TOS, chỉ tiêu cố định: "none"', () => {
    assert.equal(mockMode({ kpis: [kpi({ targetSource: 'fixed' })], reports: [report({})] }), 'none');
  });
  test('thiếu `source` (API cũ, thẻ dựng ở FE) coi là mock', () => {
    assert.equal(mockMode({ kpis: [kpi({ source: undefined })], reports: [] }), 'all');
  });
});

describe('nhãn từng khối: chỉ khi trang trộn nguồn', () => {
  test('ô KPI mock: "Số mock"; ô TOS có kế hoạch mock: "KH mock"; ô TOS không mục tiêu: không nhãn', () => {
    assert.equal(kpiMockLabel(kpi({ source: 'mock' }), 'some')?.text, 'Số mock');
    assert.equal(kpiMockLabel(kpi({}), 'some')?.text, 'KH mock');
    assert.equal(kpiMockLabel(kpi({ target: null, targetSource: null }), 'some'), null);
  });
  test('trang toàn mock hoặc toàn TOS: không gắn nhãn từng khối', () => {
    assert.equal(kpiMockLabel(kpi({ source: 'mock' }), 'all'), null);
    assert.equal(kpiMockLabel(kpi({}), 'none'), null);
  });
  test('thẻ báo cáo TOS: "KH mock" chỉ khi đang vẽ đường kế hoạch mock', () => {
    assert.equal(reportMockLabel(report({}), 'some', 'plan', 'mock')?.text, 'KH mock');
    assert.equal(reportMockLabel(report({}), 'some', 'yoy', 'mock'), null);
    assert.equal(reportMockLabel(report({}), 'some', 'plan', 'fixed'), null);
    assert.equal(reportMockLabel(report({ source: 'mock' }), 'some', 'yoy', null)?.text, 'Số mock');
  });
  test('cảnh báo mock: "Số mock"; cảnh báo TOS: không nhãn', () => {
    const a: Alert = { severity: 'warning', title: 'x', detail: 'y', tab: 'operations', source: 'mock' };
    assert.equal(alertMockLabel(a, 'some')?.text, 'Số mock');
    assert.equal(alertMockLabel({ ...a, source: 'tos' }, 'some'), null);
    assert.equal(alertMockLabel(a, 'all'), null);
  });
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

describe('planIsMockForTos (contract v1.5.1)', () => {
  test('chỉ đúng khi số là TOS và kế hoạch là mock', () => {
    assert.equal(planIsMockForTos({ source: 'tos', targetSource: 'mock' }), true);
    assert.equal(planIsMockForTos({ source: 'tos', targetSource: 'fixed' }), false);
    assert.equal(planIsMockForTos({ source: 'mock', targetSource: 'mock' }), false);
    assert.equal(planIsMockForTos({}), false);
  });
});
