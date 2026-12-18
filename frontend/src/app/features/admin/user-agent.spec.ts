import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import { describeUserAgent } from './user-agent';

describe('describeUserAgent (contract v1.16 mục 18.2)', () => {
  const cases: [string, string][] = [
    ['Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36', 'Chrome trên Windows'],
    ['Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0', 'Edge trên Windows'],
    ['Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) coc_coc_browser/131.0.0 Chrome/125.0.0.0 Safari/537.36', 'Cốc Cốc trên Windows'],
    ['Mozilla/5.0 (Macintosh; Intel Mac OS X 14_5) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.5 Safari/605.1.15', 'Safari trên macOS'],
    ['Mozilla/5.0 (iPhone; CPU iPhone OS 17_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.5 Mobile/15E148 Safari/604.1', 'Safari trên iPhone'],
    ['Mozilla/5.0 (iPhone; CPU iPhone OS 17_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/131.0.0.0 Mobile/15E148 Safari/604.1', 'Chrome trên iPhone'],
    ['Mozilla/5.0 (Linux; Android 14; SM-S918B) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/25.0 Chrome/121.0.0.0 Mobile Safari/537.36', 'Samsung Internet trên Android'],
    ['Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36', 'Chrome trên Android'],
    ['Mozilla/5.0 (X11; Ubuntu; Linux x86_64; rv:133.0) Gecko/20100101 Firefox/133.0', 'Firefox trên Linux'],
    ['Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 OPR/115.0.0.0', 'Opera trên Windows'],
  ];
  for (const [ua, label] of cases) {
    test(label, () => assert.deepEqual(describeUserAgent(ua), { label, title: ua }));
  }

  test('không đoán được: "Trình duyệt khác", chuỗi gốc ở title', () => {
    assert.deepEqual(describeUserAgent('curl/8.4.0'), { label: 'Trình duyệt khác', title: 'curl/8.4.0' });
    assert.deepEqual(describeUserAgent('PostmanRuntime/7.39.0'), { label: 'Trình duyệt khác', title: 'PostmanRuntime/7.39.0' });
  });

  test('dòng cũ không có User-Agent', () => {
    assert.deepEqual(describeUserAgent(null), { label: '—', title: null });
    assert.deepEqual(describeUserAgent('  '), { label: '—', title: null });
  });

  test('biết trình duyệt, không rõ hệ điều hành', () => {
    assert.equal(describeUserAgent('Mozilla/5.0 Firefox/133.0').label, 'Firefox');
  });
});
