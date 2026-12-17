import assert from 'node:assert/strict';
import { test } from 'node:test';
import { pageCount, pageItems, parsePaging, rangeText } from './pager-rules';

test('ít trang: hiện đủ, không có "…"', () => {
  assert.deepEqual(pageItems(1, 1), [1]);
  assert.deepEqual(pageItems(2, 5), [1, 2, 3, 4, 5]);
  assert.deepEqual(pageItems(1, 0), []);
});

test('nhiều trang: rút gọn bằng "…" quanh trang đang xem', () => {
  assert.deepEqual(pageItems(10, 20), [1, 'gap', 9, 10, 11, 'gap', 20]);
  assert.deepEqual(pageItems(1, 20), [1, 2, 3, 4, 'gap', 20]);
  assert.deepEqual(pageItems(20, 20), [1, 'gap', 17, 18, 19, 20]);
});

test('khoảng trống đúng 1 trang thì hiện trang đó, không dùng "…"', () => {
  assert.deepEqual(pageItems(4, 20), [1, 2, 3, 4, 5, 'gap', 20]);
  assert.deepEqual(pageItems(5, 7), [1, 2, 3, 4, 5, 6, 7]);
});

test('trang ngoài khoảng được kẹp lại', () => {
  assert.deepEqual(pageItems(99, 3), [1, 2, 3]);
});

test('dòng "1–32 trên 32"', () => {
  assert.equal(rangeText(1, 50, 32), '1–32 trên 32');
  assert.equal(rangeText(2, 20, 45), '21–40 trên 45');
  assert.equal(rangeText(3, 20, 45), '41–45 trên 45');
  assert.equal(rangeText(1, 100, 1234), '1–100 trên 1.234');
  assert.equal(rangeText(9, 20, 45), 'Trang 9 không có dòng nào (tổng 45)');
});

test('số trang ít nhất là 1', () => {
  assert.equal(pageCount(0, 20), 1);
  assert.equal(pageCount(41, 20), 3);
});

test('đọc từ URL: sai hoặc ngoài danh sách thì về mặc định (pageSize tối đa 100)', () => {
  assert.deepEqual(parsePaging('3', '100', 50), { page: 3, pageSize: 100 });
  assert.deepEqual(parsePaging('-1', '500', 50), { page: 1, pageSize: 50 });
  assert.deepEqual(parsePaging(null, '30', 20), { page: 1, pageSize: 20 });
  assert.deepEqual(parsePaging('abc', null, 20), { page: 1, pageSize: 20 });
});
