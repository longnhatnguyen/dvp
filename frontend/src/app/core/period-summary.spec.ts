// Chạy bằng esbuild + node:test (xem phase-03-frontend.md, mục "Test hàm thuần").
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { gap, kpiComparisons } from './format';
import { Alert, CompareMode, Dashboard, KpiValue } from './models';
import { alertDetail, periodSummary } from './period-summary';

function k(
  code: string, name: string, unit: string, format: KpiValue['format'], decimals: number, direction: KpiValue['direction'],
  value: number | null, target: number | null, targetLabel: string, previous: number | null, status: KpiValue['status'], tab: KpiValue['tab'],
): KpiValue {
  return { code, name, unit, format, decimals, direction, value, target, targetLabel, previous, status, sparkline: [], sparklineLabels: [], formula: '', tab };
}

// Số liệu thật của API, Tổng quan tháng 11/2026, tài khoản thấy hết.
const KPIS: KpiValue[] = [
  k('teu', 'Sản lượng thông qua', 'TEU', 'number', 0, 'HigherBetter', 67628, 65890, 'Kế hoạch', 61737, 'good', 'throughput'),
  k('vessel_calls', 'Lượt tàu', 'lượt', 'number', 0, 'HigherBetter', 76, 73.2111, 'Kế hoạch', 60, 'good', 'throughput'),
  k('gcr', 'Năng suất cẩu bờ', 'moves/giờ', 'number', 1, 'HigherBetter', 25.9801, 26, 'Chỉ tiêu', 26.47, 'good', 'operations'),
  k('port_stay', 'Thời gian tàu ở cảng', 'giờ', 'number', 1, 'LowerBetter', 18.9966, 20, 'Chỉ tiêu', 18.7313, 'good', 'operations'),
  k('revenue', 'Doanh thu', 'VND', 'currency', 1, 'HigherBetter', 70434469690.9785, 68938166098.6301, 'Kế hoạch', 63283136568.1016, 'good', 'finance'),
  k('profit', 'Lợi nhuận trước thuế', 'VND', 'currency', 1, 'HigherBetter', 26467289696.3469, 27488460641.1662, 'Kế hoạch', 24627363369.2447, 'warning', 'finance'),
  k('payroll', 'Quỹ lương', 'VND', 'currency', 1, 'Neutral', 15532616615.953, 15351033653.6589, 'Kế hoạch', 14333029949.9716, 'none', 'workforce'),
  k('teu_per_worker', 'Năng suất lao động', 'TEU/người', 'number', 1, 'HigherBetter', 73.6688, 71.2324, 'Kế hoạch', 68.2931, 'good', 'workforce'),
];

const ALERTS: Alert[] = [
  { severity: 'critical', title: 'Giờ tăng ca', detail: '19.609 giờ · kế hoạch 17.458 giờ (+12,3%)', tab: 'workforce' },
  { severity: 'critical', title: 'Chi phí', detail: '44,0 tỷ · kế hoạch 41,4 tỷ (+6,1%)', tab: 'finance' },
  { severity: 'critical', title: 'Biên lợi nhuận', detail: '37,6% · kế hoạch 39,9% (−5,8%)', tab: 'finance' },
  { severity: 'critical', title: 'Khu A – Hàng xuất quá tải', detail: 'Chiếm dụng 88,4% · ngưỡng 85%', tab: 'operations' },
  { severity: 'warning', title: 'Cẩu QC06 năng suất thấp', detail: '20,8 moves/giờ · chỉ tiêu 26', tab: 'operations' },
  { severity: 'warning', title: 'Năng suất giải phóng tàu', detail: '45,7 moves/giờ · chỉ tiêu 48,0 moves/giờ (−4,8%)', tab: 'operations' },
  { severity: 'warning', title: 'Chiếm dụng bãi', detail: '73,2% · chỉ tiêu 70,0% (+4,5%)', tab: 'operations' },
  { severity: 'warning', title: 'Lợi nhuận trước thuế', detail: '26,5 tỷ · kế hoạch 27,5 tỷ (−3,7%)', tab: 'finance' },
  { severity: 'warning', title: 'Chi phí/TEU', detail: '650.133 đ · kế hoạch 629.074 đ (+3,3%)', tab: 'finance' },
  { severity: 'warning', title: 'Doanh thu/TEU', detail: '1,04 triệu · kế hoạch 1,05 triệu (−0,5%)', tab: 'finance' },
];

function dash(compare: CompareMode, kpis = KPIS, alerts = ALERTS): Dashboard {
  return {
    tab: 'overview',
    period: { type: 'month', year: 2026, index: 11, label: 'Tháng 11/2026', start: '2026-11-01', end: '2026-11-30', partial: false },
    compare,
    compareLabel: compare === 'yoy' ? 'Cùng kỳ 2025' : 'Kế hoạch',
    dataAsOf: '2026-11-30',
    simulated: true,
    kpis,
    reports: [],
    alerts,
  };
}

/** Mọi số trong câu phải là số mà ô KPI đang hiện (bỏ dấu, vì câu nói bằng chữ "vượt", "thấp hơn"). */
function assertMatchesTiles(sentence: string, mode: CompareMode, codes: string[]): void {
  for (const code of codes) {
    const line = kpiComparisons(KPIS.find(x => x.code === code)!).find(l => l.kind === mode)!;
    if (line.gap.pct) assert.ok(sentence.includes(line.gap.pct), `${code}: thiếu ${line.gap.pct}`);
    if (KPIS.find(x => x.code === code)!.format === 'currency') assert.ok(sentence.includes(line.gap.abs), `${code}: thiếu ${line.gap.abs}`);
  }
}

test('11/2026 so với kế hoạch', () => {
  const s = periodSummary(dash('plan'));
  assert.equal(
    s,
    'Sản lượng vượt KH 2,6%, doanh thu vượt KH 1,50 tỷ (2,2%), nhưng lợi nhuận thấp hơn KH 1,02 tỷ (3,7%). ' +
      '4 mục nghiêm trọng: giờ tăng ca, chi phí, biên lợi nhuận, khu A – Hàng xuất quá tải; 6 mục cần theo dõi.',
  );
  assertMatchesTiles(s, 'plan', ['teu', 'revenue', 'profit']);
});

test('11/2026 so với cùng kỳ', () => {
  const s = periodSummary(dash('yoy'));
  assert.equal(
    s,
    'So với cùng kỳ 2025, sản lượng tăng 9,5%, doanh thu tăng 7,15 tỷ (11,3%), lợi nhuận tăng 1,84 tỷ (7,5%). ' +
      'Theo KH và chỉ tiêu, 4 mục nghiêm trọng: giờ tăng ca, chi phí, biên lợi nhuận, khu A – Hàng xuất quá tải; 6 mục cần theo dõi.',
  );
  assertMatchesTiles(s, 'yoy', ['teu', 'revenue', 'profit']);
});

test('tp.kythuat: không có sản lượng, doanh thu, lợi nhuận thì chỉ còn phần cảnh báo', () => {
  const kpis = KPIS.filter(x => ['gcr', 'port_stay'].includes(x.code)).concat(
    k('payroll', 'Quỹ lương', 'VND', 'currency', 1, 'Neutral', 785820877.55, null, 'Kế hoạch', 725145000, 'none', 'workforce'),
  );
  const alerts = ALERTS.filter(a => a.tab === 'operations');
  assert.equal(
    periodSummary(dash('plan', kpis, alerts)),
    '1 mục nghiêm trọng: khu A – Hàng xuất quá tải; 3 mục cần theo dõi.',
  );
});

test('không có ngoại lệ', () => {
  const kpis = KPIS.map(x => (x.code === 'profit' ? { ...x, value: 27500000000, status: 'good' as const } : x));
  assert.equal(
    periodSummary(dash('plan', kpis, [])),
    'Sản lượng vượt KH 2,6%, doanh thu vượt KH 1,50 tỷ (2,2%), lợi nhuận đạt KH. Tất cả chỉ tiêu đạt kế hoạch.',
  );
});

test('chỉ có mục cần theo dõi thì gọi tên chúng', () => {
  const alerts = ALERTS.filter(a => a.severity === 'warning').slice(0, 2);
  assert.ok(periodSummary(dash('plan', KPIS, alerts)).endsWith('2 mục cần theo dõi: cẩu QC06 năng suất thấp, năng suất giải phóng tàu.'));
});

test('quá 4 mục nghiêm trọng thì gộp phần còn lại', () => {
  const alerts = [...ALERTS.slice(0, 4), { ...ALERTS[0], title: 'Chi phí/TEU' }, { ...ALERTS[0], title: 'Doanh thu/TEU' }];
  assert.ok(periodSummary(dash('plan', KPIS, alerts)).includes('khu A – Hàng xuất quá tải và 2 mục khác.'));
});

test('so cùng kỳ khi chưa có số năm trước', () => {
  const kpis = KPIS.map(x => ({ ...x, previous: null }));
  assert.ok(periodSummary(dash('yoy', kpis)).startsWith('Chưa có số liệu cùng kỳ năm trước để so sánh. Theo KH và chỉ tiêu, 4 mục'));
});

test('mốc bằng 0: số tuyệt đối kèm đơn vị', () => {
  const kpis = KPIS.map(x => (x.code === 'teu' ? { ...x, target: 0 } : x));
  assert.ok(periodSummary(dash('plan', kpis)).startsWith('Sản lượng vượt KH 67.628 TEU,'));
});

test('lợi nhuận âm: nói lãi/lỗ, không ghi %', () => {
  const loss = (value: number, previous: number, target: number) =>
    KPIS.map(x => (x.code === 'profit' ? { ...x, value, previous, target } : x));
  assert.ok(periodSummary(dash('yoy', loss(-1.23e9, -3.5e9, 2e9))).includes(', lỗ 1,23 tỷ (cùng kỳ lỗ 3,50 tỷ).'));
  assert.ok(periodSummary(dash('plan', loss(-1.23e9, -3.5e9, 2e9))).includes('lỗ 1,23 tỷ, trong khi KH lãi 2,00 tỷ.'));
  assert.ok(periodSummary(dash('yoy', loss(1.23e9, -3.5e9, 2e9))).includes('lãi 1,23 tỷ, trong khi cùng kỳ lỗ 3,50 tỷ.'));
  assert.equal(gap(-1.23e9, -3.5e9, 'currency', 1).text, '+2,27 tỷ');
});

test('cảnh báo v1.1 có số thì định dạng như ô KPI', () => {
  const margin: Alert = {
    ...ALERTS[2], kpiCode: 'margin', value: 37.5772, reference: 39.8741, referenceKind: 'plan', unit: '%', format: 'percent', decimals: 1,
  };
  assert.equal(alertDetail(margin), '37,6% · KH 39,9% · −2,3 điểm %');
  const cost: Alert = {
    ...ALERTS[1], kpiCode: 'cost', value: 43967179994.6316, reference: 41449705457.4639, referenceKind: 'plan', unit: 'VND', format: 'currency', decimals: 1,
  };
  assert.equal(alertDetail(cost), '44,0 tỷ đ · KH 41,4 tỷ · +2,52 tỷ (+6,1%)');
  const yard: Alert = {
    ...ALERTS[3], reportId: 'op_yard', value: 88.3537, reference: 85, referenceKind: 'threshold', unit: '%', format: 'percent', decimals: 1,
  };
  assert.equal(alertDetail(yard), '88,4% · chỉ tiêu 85,0% · +3,4 điểm %');
  // Làm tròn ra chênh 0 thì thêm chữ số thập phân; thiếu decimals dùng 1; thiếu referenceKind thì không ghi "KH".
  assert.equal(alertDetail({ ...yard, value: 85.04 }), '85,04% · chỉ tiêu 85,00% · +0,04 điểm %');
  assert.equal(alertDetail({ ...yard, decimals: null, referenceKind: null }), '88,4% · so với 85,0% · +3,4 điểm %');
  // API cũ: giữ nguyên chuỗi của server.
  assert.equal(alertDetail(ALERTS[0]), ALERTS[0].detail);
  // Ô Biên lợi nhuận ở màn Tài chính cũng ra −2,3 điểm %.
  assert.equal(gap(37.5772, 39.8741, 'percent', 1).text, '−2,3 điểm %');
});

test('v1.5.1: sản lượng TOS so với KH mock ghi "KH mock", không xếp vào vế tốt/xấu', () => {
  // Sản lượng thấp hơn KH mock, doanh thu và lợi nhuận tốt: không được nối "nhưng" như một vế xấu.
  const kpis = KPIS.map(x =>
    x.code === 'teu' ? { ...x, value: 60000, source: 'tos' as const, targetSource: 'mock' as const, status: null }
    : x.code === 'profit' ? { ...x, value: 27500000000, status: 'good' as const } : x);
  const s = periodSummary(dash('plan', kpis, []));
  assert.ok(s.startsWith('Sản lượng thấp hơn KH mock '), s);
  assert.ok(!s.includes(', nhưng '), s);
});
