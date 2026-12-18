// Đổi chuỗi User-Agent thành chữ dễ đọc (contract v1.16 mục 18.2). Hàm thuần, không import Angular.

export interface UaText {
  /** "Chrome trên Windows"; không đoán được thì "Trình duyệt khác"; không có chuỗi thì "—". */
  label: string;
  /** Chuỗi gốc để hiện ở `title`; null khi không có. */
  title: string | null;
}

/** Thứ tự quan trọng: Edge, Opera, Cốc Cốc, Samsung đều có chữ "Chrome", Chrome có chữ "Safari". */
const BROWSERS: [RegExp, string][] = [
  [/\bEdg(e|A|iOS)?\//, 'Edge'],
  [/\b(OPR|Opera|OPT)\//, 'Opera'],
  [/coc_coc_browser|CocCoc/i, 'Cốc Cốc'],
  [/SamsungBrowser\//, 'Samsung Internet'],
  [/\b(Firefox|FxiOS)\//, 'Firefox'],
  [/\b(Chrome|CriOS|Chromium)\//, 'Chrome'],
  [/Version\/[\d.]+.*Safari\//, 'Safari'],
];

const SYSTEMS: [RegExp, string][] = [
  [/iPhone/, 'iPhone'],
  [/iPad/, 'iPad'],
  [/Android/, 'Android'],
  [/Windows NT|Windows Phone|Win64/, 'Windows'],
  [/CrOS/, 'ChromeOS'],
  [/Macintosh|Mac OS X/, 'macOS'],
  [/Linux/, 'Linux'],
];

export function describeUserAgent(ua: string | null | undefined): UaText {
  const raw = (ua ?? '').trim();
  if (!raw) return { label: '—', title: null };
  const browser = BROWSERS.find(([re]) => re.test(raw))?.[1];
  if (!browser) return { label: 'Trình duyệt khác', title: raw };
  const os = SYSTEMS.find(([re]) => re.test(raw))?.[1];
  return { label: os ? `${browser} trên ${os}` : browser, title: raw };
}
