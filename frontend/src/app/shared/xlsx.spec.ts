import assert from 'node:assert/strict';
import { test } from 'node:test';
import { colName, crc32, sheetName, toXlsx, xmlText } from './xlsx';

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

test('gói xlsx: chữ ký zip, đủ 6 phần, số là ô số, chữ "=1+1" là chữ', () => {
  const bytes = toXlsx({ name: 'Hãng', header: ['Hạng mục', 'TEU'], rows: [['SIT', 17802], ['=1+1', 1.5], ['X', null]], footer: ['Tổng', 17803.5] });
  const dv = new DataView(bytes.buffer, bytes.byteOffset);
  assert.equal(dv.getUint32(0, true), 0x04034b50);
  assert.equal(dv.getUint32(bytes.length - 22, true), 0x06054b50);
  assert.equal(dv.getUint16(bytes.length - 12, true), 6);
  const text = new TextDecoder().decode(bytes);
  assert.match(text, /<c r="B2" s="2"><v>17802<\/v><\/c>/);
  assert.match(text, /<c r="B3" s="3"><v>1.5<\/v><\/c>/);
  assert.match(text, /<c r="A3" t="inlineStr"><is><t xml:space="preserve">=1\+1<\/t>/);
  assert.match(text, /<c r="B5" s="5"><v>17803.5<\/v><\/c>/);
  assert.doesNotMatch(text, /r="B4"/);
});
