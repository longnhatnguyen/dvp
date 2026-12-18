// Khoá quy tắc số tiền của contract mục 11 (BE và FE như nhau). Chạy bằng esbuild + node:test.
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { formatParts, formatShort, formatSignedPercent, formatValue, gap } from './format';

test('contract mục 11: ví dụ trong bảng', () => {
  assert.equal(formatValue(26_512_300_000, 'currency', 1, 'VND'), '26,5 tỷ đ');
  assert.equal(formatValue(1_041_499, 'currency', 0, 'VND/TEU'), '1,04 triệu đ/TEU');
  assert.equal(formatValue(229_677, 'currency', 0, 'VND/TEU'), '229.677 đ/TEU');
});

test('contract mục 11: hai số khác nhau không hiện giống nhau', () => {
  assert.equal(formatShort(1_041_499, 'currency', 0), '1,04 triệu');
  assert.equal(formatShort(1_046_261, 'currency', 0), '1,05 triệu');
});

test('contract mục 11: mốc 9,995 đổi từ 2 sang 1 chữ số thập phân', () => {
  assert.equal(formatParts(9_994_000_000, 'currency', 1, 'VND').value, '9,99');
  assert.equal(formatParts(9_996_000_000, 'currency', 1, 'VND').value, '10,0');
  assert.equal(formatParts(9_996_000, 'currency', 1, 'VND').value, '10,0');
  assert.equal(formatParts(15_532_616_615, 'currency', 1, 'VND').value, '15,5');
});

test('contract mục 11: ngưỡng đổi đơn vị', () => {
  assert.deepEqual(formatParts(999_999, 'currency', 0, 'VND'), { value: '999.999', unit: 'đ' });
  assert.deepEqual(formatParts(1_000_000, 'currency', 0, 'VND'), { value: '1,00', unit: 'triệu đ' });
  assert.deepEqual(formatParts(1_000_000_000, 'currency', 0, 'VND'), { value: '1,00', unit: 'tỷ đ' });
});

test('contract mục 11: ngưỡng "triệu" tính trên số sau khi làm tròn hiển thị', () => {
  // 999.999,6 làm tròn thành 1.000.000: phải ghi "1,00 triệu", không phải "1.000.000 đ".
  assert.equal(formatValue(999_999.6, 'currency', 0, 'VND'), '1,00 triệu đ');
  assert.equal(formatValue(-999_999.6, 'currency', 0, 'VND'), '−1,00 triệu đ');
  assert.equal(formatValue(999_999.4, 'currency', 0, 'VND'), '999.999 đ');
  assert.equal(formatShort(999_999.5, 'currency', 0), '1,00 triệu');
});

test('contract mục 11: từ 999.950.000 trở lên ghi "tỷ"', () => {
  assert.equal(formatValue(999_949_999, 'currency', 1, 'VND'), '999,9 triệu đ');
  assert.equal(formatValue(999_950_000, 'currency', 1, 'VND'), '1,00 tỷ đ');
  assert.equal(formatValue(999_990_000, 'currency', 1, 'VND'), '1,00 tỷ đ');
  assert.equal(formatValue(-999_960_000, 'currency', 1, 'VND'), '−1,00 tỷ đ');
});

test('số đếm và số % không theo mục 11, dùng decimals của KPI', () => {
  assert.equal(formatValue(67_628, 'number', 0, 'TEU'), '67.628 TEU');
  assert.equal(formatValue(37.5772, 'percent', 1, '%'), '37,6%');
});

test('số âm dùng dấu trừ chuẩn', () => {
  assert.equal(formatValue(-1_021_170_945, 'currency', 1, 'VND'), '−1,02 tỷ đ');
  assert.equal(formatValue(-18.9, 'number', 1, ''), '−18,9');
});

test('chênh lệch: số tiền ghi số tuyệt đối và %, chỉ tiêu % ghi chênh thẳng, không đơn vị', () => {
  assert.equal(gap(26_467_289_696.35, 27_488_460_641.17, 'currency', 1).text, '−1,02 tỷ (−3,7%)');
  assert.equal(gap(70_434_469_690.98, 68_938_166_098.63, 'currency', 1).text, '+1,50 tỷ (+2,2%)');
  assert.equal(gap(1_041_498.635, 1_046_261.4372, 'currency', 0).text, '−4.763 đ (−0,5%)');
  assert.equal(gap(37.5772, 39.8741, 'percent', 1).text, '−2,3');
  assert.equal(gap(67_628, 65_890, 'number', 0).text, '+1.738 (+2,6%)');
});

test('chênh lệch: % và chênh tỷ lệ tính trên giá trị thô, số tuyệt đối làm tròn sau', () => {
  // Lượt tàu 76 so với KH 73,2111: hiệu thô 2,79 hiện "+3", % thô 3,8% (không phải 3/73 = 4,1%).
  assert.equal(gap(76, 73.2111, 'number', 0).text, '+3 (+3,8%)');
  // Chiếm dụng 73,1734% so với 70%: 3,1734 điểm hiện "+3,2".
  assert.equal(gap(73.1734, 70, 'percent', 1).text, '+3,2');
});

test('chênh lệch: mốc bằng 0 thì ghi số tuyệt đối kèm đơn vị, không ghi %', () => {
  assert.equal(gap(5, 0, 'number', 0, 'lượt').text, '+5 lượt');
  assert.equal(gap(5e9, 0, 'currency', 1, 'VND').text, '+5,00 tỷ');
});

test('chênh lệch: bằng mốc sau làm tròn (như API) thì không tô màu', () => {
  const g = gap(25.9801, 26, 'number', 1);
  assert.equal(g.text, '0,0 (−0,1%)');
  assert.equal(g.met, true);
});

test('chênh lệch: % làm tròn về 0 thì không gắn dấu', () => {
  // Mỗi phần mang dấu của chính số đã làm tròn, như ca "0,0 (−0,1%)".
  assert.equal(gap(100_001, 100_000, 'number', 0).text, '+1 (0,0%)');
  assert.equal(gap(99_999, 100_000, 'number', 0).text, '−1 (0,0%)');
  assert.equal(gap(100_000.4, 100_000, 'number', 0).text, '0 (0,0%)');
});

test('tăng trưởng: % làm tròn về 0 thì không có dấu + hay − giả', () => {
  assert.equal(formatSignedPercent(0.04), '0,0%');
  assert.equal(formatSignedPercent(-0.04), '0,0%');
  assert.equal(formatSignedPercent(0.05), '+0,1%');
  assert.equal(formatSignedPercent(-2.34), '−2,3%');
});
