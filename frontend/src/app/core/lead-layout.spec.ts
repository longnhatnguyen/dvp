import assert from 'node:assert/strict';
import { test } from 'node:test';
import { leadLayout } from './lead-layout';

const codes = (n: number) => ['teu', ...Array.from({ length: n - 1 }, (_, i) => `k${i}`)];

test('hai hàng ô nhỏ luôn kín, với mọi số ô từ 3 đến 8', () => {
  for (let n = 3; n <= 8; n++) {
    const { units, spans } = leadLayout(codes(n))!;
    assert.equal(spans.length, n - 1, `${n} ô`);
    assert.equal(spans.reduce((a, b) => a + b, 0), units * 2, `${n} ô`);
  }
  assert.deepEqual(leadLayout(codes(6)), { units: 6, leadFr: 6 * 0.37, spans: [3, 3, 2, 2, 2] });
});

test('ô sản lượng không hẹp hơn ô ở hàng dưới', () => {
  for (let n = 3; n <= 8; n++) {
    const { leadFr, spans } = leadLayout(codes(n))!;
    assert.ok(leadFr >= spans[spans.length - 1], `${n} ô`);
  }
});

test('không có ô sản lượng ở đầu hoặc quá ít ô thì giữ lưới đều', () => {
  assert.equal(leadLayout(['bph', 'port_stay', 'x']), null);
  assert.equal(leadLayout(['teu', 'vessel_calls']), null);
  assert.equal(leadLayout([]), null);
});
