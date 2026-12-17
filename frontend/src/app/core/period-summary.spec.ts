// Chạy bằng esbuild + node:test (xem phase-03-frontend.md, mục "Test hàm thuần").
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { gap, kpiComparisons } from './format';
import { Alert, Dashboard, KpiValue } from './models';
import { alertDetail, periodSummary } from './period-summary';

function k(code: string, name: string, unit: string, value: number | null, previous: number | null, over: Partial<KpiValue> = {}): KpiValue {
  return {
    code, name, unit, format: 'number', decimals: 0, direction: 'HigherBetter', value, target: null, targetLabel: '', previous,
    status: 'none', sparkline: [], sparklineLabels: [], formula: '', tab: 'throughput', ...over,
  };
}

// Số thật của API v1.6, Tổng quan tháng 5/2026.
const KPIS: KpiValue[] = [
  k('teu', 'Sản lượng thông qua', 'TEU', 17258, 48713),
  k('vessel_calls', 'Lượt tàu', 'lượt', 21, 42),
  k('bph', 'Năng suất giải phóng tàu', 'moves/giờ', 40.2352, 47.1976, { decimals: 1, tab: 'operations' }),
];

const EMPTY_RATIO: Alert = {
  severity: 'critical', title: 'Tỷ lệ container rỗng', detail: '31,2% · ngưỡng 25,0% (+6,2 điểm %)', tab: 'throughput',
  kpiCode: 'empty_ratio', value: 31.2, reference: 25, referenceKind: 'threshold', unit: '%', format: 'percent', decimals: 1,
};
const BERTH: Alert = { ...EMPTY_RATIO, severity: 'warning', title: 'Chiếm dụng cầu bến', kpiCode: 'berth_occupancy', tab: 'operations', value: 74.6, reference: 70 };

function dash(kpis = KPIS, alerts: Alert[] = []): Dashboard {
  return {
    tab: 'overview',
    period: { type: 'month', year: 2026, index: 5, label: 'Tháng 5/2026', start: '2026-05-01', end: '2026-05-31', partial: false },
    compare: 'yoy', compareLabel: 'Cùng kỳ 2025', dataAsOf: '2026-12-17', simulated: false, kpis, reports: [], alerts,
  };
}

test('5/2026 so cùng kỳ: số trong câu là số của ô KPI', () => {
  const s = periodSummary(dash());
  assert.equal(s, 'So với cùng kỳ 2025, sản lượng giảm 64,6%, lượt tàu giảm 50,0%.');
  for (const code of ['teu', 'vessel_calls']) {
    const line = kpiComparisons(KPIS.find(x => x.code === code)!).find(l => l.kind === 'yoy')!;
    assert.ok(s.includes(line.gap.pct!), code);
  }
});

test('vượt ngưỡng: gọi tên mục nghiêm trọng trước, đếm mục cần theo dõi', () => {
  assert.ok(periodSummary(dash(KPIS, [EMPTY_RATIO, BERTH])).endsWith(' 1 mục vượt ngưỡng nghiêm trọng: tỷ lệ container rỗng; 1 mục cần theo dõi.'));
  assert.ok(periodSummary(dash(KPIS, [BERTH])).endsWith(' 1 mục cần theo dõi: chiếm dụng cầu bến.'));
});

test('không cảnh báo: chỉ nói "không vượt ngưỡng" khi có KPI có ngưỡng', () => {
  assert.ok(!periodSummary(dash()).includes('ngưỡng'));
  const withThreshold = [...KPIS, k('empty_ratio', 'Tỷ lệ rỗng', '%', 18.2, 30.1, { format: 'percent', decimals: 1, target: 25, status: 'good' })];
  assert.ok(periodSummary(dash(withThreshold)).endsWith('Không có chỉ tiêu nào vượt ngưỡng.'));
});

test('chưa có số năm trước', () => {
  const kpis = KPIS.map(x => ({ ...x, previous: null }));
  assert.equal(periodSummary(dash(kpis)), 'Chưa có số liệu cùng kỳ năm trước để so sánh.');
});

test('không có KPI sản lượng (chỉ quyền Khai thác): chỉ còn phần cảnh báo', () => {
  assert.equal(periodSummary(dash([KPIS[2]], [BERTH])), '1 mục cần theo dõi: chiếm dụng cầu bến.');
});

test('quá 4 mục nghiêm trọng thì gộp phần còn lại', () => {
  const alerts = [1, 2, 3, 4, 5, 6].map(i => ({ ...EMPTY_RATIO, title: `Mục ${i}` }));
  assert.ok(periodSummary(dash(KPIS, alerts)).includes('mục 4 và 2 mục khác.'));
});

test('mốc bằng 0: số tuyệt đối kèm đơn vị', () => {
  const kpis = KPIS.map(x => (x.code === 'teu' ? { ...x, previous: 0 } : x));
  assert.ok(periodSummary(dash(kpis)).startsWith('So với cùng kỳ 2025, sản lượng tăng 17.258 TEU,'));
});

test('cảnh báo ngưỡng định dạng như ô KPI', () => {
  assert.equal(alertDetail(EMPTY_RATIO), '31,2% · ngưỡng 25,0% · +6,2 điểm %');
  // Làm tròn ra chênh 0 thì thêm chữ số thập phân; thiếu referenceKind thì ghi "so với".
  assert.equal(alertDetail({ ...EMPTY_RATIO, value: 25.04 }), '25,04% · ngưỡng 25,00% · +0,04 điểm %');
  assert.equal(alertDetail({ ...EMPTY_RATIO, decimals: null, referenceKind: null }), '31,2% · so với 25,0% · +6,2 điểm %');
  // Thiếu số: giữ nguyên chuỗi của server.
  assert.equal(alertDetail({ ...EMPTY_RATIO, value: null }), EMPTY_RATIO.detail);
  assert.equal(gap(31.2, 25, 'percent', 1).text, '+6,2 điểm %');
});

test('v1.7 so kỳ trước: nhãn lấy từ compareLabel của API', () => {
  const d = { ...dash(), compare: 'prev' as const, compareLabel: 'Kỳ trước 01–30/04/2026' };
  assert.ok(periodSummary(d).startsWith('So với kỳ trước 01–30/04/2026, sản lượng giảm 64,6%'));
  const none = { ...d, kpis: KPIS.map(x => ({ ...x, previous: null })) };
  assert.equal(periodSummary(none), 'Chưa có số liệu kỳ trước để so sánh.');
  const same = { ...d, kpis: [{ ...KPIS[0], previous: KPIS[0].value }] };
  assert.equal(periodSummary(same), 'So với kỳ trước 01–30/04/2026, sản lượng bằng kỳ trước.');
});
