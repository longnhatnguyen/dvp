import { test } from 'node:test';
import assert from 'node:assert/strict';
import { parseDay } from './date-parse';

test('parseDay nhận dd/mm/yyyy, d/m/yyyy, dấu - và . và yyyy-mm-dd', () => {
  assert.equal(parseDay('17/12/2026'), '2026-12-17');
  assert.equal(parseDay(' 1/2/2026 '), '2026-02-01');
  assert.equal(parseDay('17-12-2026'), '2026-12-17');
  assert.equal(parseDay('17.12.2026'), '2026-12-17');
  assert.equal(parseDay('2026-12-17'), '2026-12-17');
});

test('parseDay từ chối ngày không có thật và chuỗi sai dạng', () => {
  assert.equal(parseDay('31/02/2026'), null);
  assert.equal(parseDay('29/02/2025'), null);
  assert.equal(parseDay('00/01/2026'), null);
  assert.equal(parseDay('12/13/2026'), null);
  assert.equal(parseDay('17/12/26'), null);
  assert.equal(parseDay('abc'), null);
  assert.equal(parseDay(''), null);
});

test('parseDay nhận 29/02 năm nhuận', () => {
  assert.equal(parseDay('29/02/2028'), '2028-02-29');
});
