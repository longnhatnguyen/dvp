import assert from 'node:assert/strict';
import { test } from 'node:test';
import { colName, crc32, sheetName, toXlsx, xlsxFileName, xmlText } from './xlsx';

test('crc32 theo chuẩn zip', () => {
  assert.equal(crc32(new TextEncoder().encode('123456789')), 0xcbf43926);
});

test('tên cột Excel', () => {
  assert.deepEqual([0, 25, 26, 27, 701, 702].map(colName), ['A', 'Z', 'AA', 'AB', 'ZZ', 'AAA']);
});

test('thoát XML và bỏ ký tự điều khiển', () => {
  assert.equal(xmlText('a<b>&"c"\u0001'), 'a&lt;b&gt;&amp;&quot;c&quot;');
});

test('tên trang tính hợp lệ', () => {
  assert.equal(sheetName('Sản lượng [TEU]: theo hãng/tháng và còn rất dài nữa'), 'Sản lượng  TEU   theo hãng thán');
  assert.equal(sheetName('???'), 'Sheet1');
});

test('gói xlsx: chữ ký zip, đủ 6 phần, phần đầu không gộp ô, bảng kẻ viền, số là ô số, chữ "=1+1" là chữ', () => {
  const bytes = toXlsx({
    name: 'Hãng', title: 'Sản lượng theo hãng', info: [['Người xuất', 'Quản trị (admin)'], ['Thời gian xuất', '17/12/2026 15:05']],
    header: ['Hạng mục', 'TEU', 'Tỷ trọng (%)'], rows: [['SIT', 17802, 76.15], ['=1+1', 1.5, null]], footer: ['Tổng', 17803.5, 100],
  });
  const dv = new DataView(bytes.buffer, bytes.byteOffset);
  assert.equal(dv.getUint32(0, true), 0x04034b50);
  assert.equal(dv.getUint32(bytes.length - 22, true), 0x06054b50);
  assert.equal(dv.getUint16(bytes.length - 12, true), 6);
  const text = new TextDecoder().decode(bytes);
  // Dòng 1 tiêu đề, 2–3 thông tin, 4 trống, 5 tiêu đề cột, 6–7 số liệu, 8 tổng.
  assert.match(text, /<c r="A1" t="inlineStr" s="1">/);
  assert.match(text, /<c r="B3" t="inlineStr" s="3"><is><t xml:space="preserve">17\/12\/2026 15:05/);
  assert.doesNotMatch(text, /mergeCell/);
  assert.match(text, /<pane ySplit="5" topLeftCell="A6"/);
  assert.match(text, /<c r="B6" s="6"><v>17802<\/v><\/c>/);
  assert.match(text, /<c r="C6" s="7"><v>76.15<\/v><\/c>/);
  assert.match(text, /<c r="A7" t="inlineStr" s="5"><is><t xml:space="preserve">=1\+1<\/t>/);
  assert.match(text, /<c r="C7" s="5"\/>/);
  assert.match(text, /<c r="B8" s="10"><v>17803.5<\/v><\/c>/);
});

test('tên file tải về: tên báo cáo và kỳ, bỏ ký tự cấm', () => {
  const d = new Date(2026, 11, 17);
  assert.equal(xlsxFileName('Sản lượng theo hãng tàu', 'Tháng 12/2026', d), 'Sản lượng theo hãng tàu - Tháng 12-2026.xlsx');
  assert.equal(xlsxFileName('TEU: tổng?', null, d), 'TEU- tổng- - 17-12-2026.xlsx');
});
