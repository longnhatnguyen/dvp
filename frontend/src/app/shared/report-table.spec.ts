// Bảng tương ứng với biểu đồ: dòng Tổng của bảng theo phòng (I-3) và cột Tác động của cầu lợi nhuận. Chạy bằng esbuild + node:test.
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { Report } from '../core/models';
import { BRIDGE_ID } from './chart-options';
import { DEPT_REPORT_ID, buildTable } from './report-table';

const ROUNDING_NOTE = 'Số đã làm tròn; dòng Tổng tính từ số chưa làm tròn.';

function dept(pay: (number | null)[], heads: (number | null)[], income: (number | null)[]): Report {
  return {
    id: DEPT_REPORT_ID, title: '', subtitle: null, kind: 'hbar', unit: 'người', format: 'number', decimals: 0,
    categories: pay.map((_, i) => `Phòng ${i + 1}`),
    series: [
      { name: 'Lao động', role: 'actual', data: heads },
      { name: 'Quỹ lương', role: 'table', data: pay, unit: 'VND', format: 'currency', decimals: 1 },
      { name: 'Thu nhập bình quân', role: 'table', data: income, unit: 'VND/người/tháng', format: 'currency', decimals: 1 },
    ],
  } as Report;
}

test('bảng theo phòng: tổng các số hiển thị lệch Tổng hiển thị thì có ghi chú làm tròn', () => {
  // 1,234 + 1,234 + 1,234 tỷ hiện 1,23 ×3 = 3,69, còn Tổng từ số thô 3,702 hiện 3,70.
  const t = buildTable(dept([1.234e9, 1.234e9, 1.234e9], [10, 20, 30], [15e6, 16e6, 17e6]), 'plan');
  assert.deepEqual(t.rows.map(r => r[1].text), ['1,23', '1,23', '1,23']);
  assert.equal(t.footer![1].text, '3,70');
  assert.equal(t.footnote, ROUNDING_NOTE);
});

test('bảng theo phòng: cộng các số hiển thị khớp Tổng thì không có ghi chú', () => {
  const t = buildTable(dept([1.2e9, 2.3e9], [10, 20], [15e6, 16e6]), 'plan');
  assert.equal(t.footer![1].text, '3,50');
  assert.equal(t.footnote, undefined);
});

test('bảng theo phòng: cột mọi dòng đều null thì Tổng ghi "—"', () => {
  const t = buildTable(dept([null, null], [10, 20], [null, null]), 'plan');
  assert.equal(t.footer![1].text, '—');
  assert.equal(t.footer![1].raw, null);
  assert.equal(t.footer![3].text, '—');
  assert.equal(t.footer![2].text, '30');
  assert.equal(t.footnote, undefined);
});

function bridge(values: number[]): Report {
  return {
    id: BRIDGE_ID, title: '', subtitle: null, kind: 'waterfall', unit: 'VND', format: 'currency', decimals: 1,
    categories: ['LN kế hoạch', 'Doanh thu', 'Chi phí', 'LN thực hiện'],
    series: [{ name: 'Giá trị', role: 'actual', data: values }],
  } as Report;
}

test('cầu lợi nhuận: số giữ dấu, cột chênh bằng 0 ghi trung tính', () => {
  const t = buildTable(bridge([2e9, 0, -3.23e9, -1.23e9]), 'plan');
  assert.deepEqual(t.rows.map(r => r[1].text), ['2,00 tỷ đ', '0 đ', '−3,23 tỷ đ', '−1,23 tỷ đ']);
  assert.deepEqual(t.rows.map(r => r[2].text), ['—', 'Không đổi', 'Giảm lợi nhuận', '—']);
});
