// Nguồn số (contract v1.4 mục 8): phân biệt số TOS với số mock trên giao diện, và dòng "Cập nhật lúc".
// Không phụ thuộc Angular để chạy spec bằng node:test.
import type { Alert, CompareMode, KpiValue, Report } from './models';

/** v1.5.1: số TOS so với kế hoạch còn là mock. Không tô tốt/xấu cho phép so này (API cũng trả `status = null`). */
export function planIsMockForTos(k: Pick<KpiValue, 'source' | 'targetSource'>): boolean {
  return k.source === 'tos' && k.targetSource === 'mock';
}

/**
 * - `none`: mọi khối là số TOS, kế hoạch không phải mock: không gắn nhãn gì.
 * - `all`: mọi khối là số mock: một nhãn ở hàng tiêu đề trang, không gắn từng khối (tránh lặp 8 ô, 6 thẻ cùng một nhãn).
 * - `some`: trộn: nhãn ở tiêu đề trang, và nhãn nhỏ ở đúng khối còn mock.
 */
export type MockMode = 'none' | 'some' | 'all';

/** Thiếu `source` (API cũ, hoặc thẻ dựng ở FE từ KPI mock) thì coi là mock: không để số giả trông như số thật. */
function isMock(source: string | null | undefined): boolean {
  return source !== 'tos';
}

export function mockMode(d: { kpis: readonly KpiValue[]; reports: readonly Report[] }): MockMode {
  const values = [...d.kpis.map(k => k.source), ...d.reports.map(r => r.source)];
  if (values.length === 0) return 'none';
  const mock = values.filter(isMock).length;
  if (mock === values.length) return 'all';
  return mock > 0 || d.kpis.some(k => k.targetSource === 'mock') ? 'some' : 'none';
}

/**
 * Bật/tắt nhãn "Số mock"/"KH mock" trên giao diện. Tắt từ 17/12/2026 theo yêu cầu user: giai đoạn này mọi số đều là số
 * thử nghiệm (TOS test + mock), nhãn gây rối. Logic phân loại nguồn giữ nguyên để bật lại khi lên dữ liệu thật.
 */
export const SHOW_MOCK_LABELS = false;

export interface MockLabel {
  text: string;
  /** Câu giải thích đầy đủ: dùng cho `title` và cho trình đọc màn hình. */
  detail: string;
}

export const PAGE_MOCK_LABEL: Record<Exclude<MockMode, 'none'>, MockLabel> = {
  all: { text: 'Số mock', detail: 'Mọi số trên màn này là số mock, sinh tự động để minh hoạ, chưa phải số thật của cảng.' },
  some: { text: 'Có số mock', detail: 'Khối gắn nhãn "Số mock" hoặc "KH mock" chưa phải số thật của cảng. Số còn lại lấy từ TOS.' },
};

const VALUE_MOCK: MockLabel = { text: 'Số mock', detail: 'Số thực hiện của khối này là số mock, chưa phải số thật của cảng.' };
const PLAN_MOCK: MockLabel = { text: 'KH mock', detail: 'Số thực hiện lấy từ TOS; kế hoạch là số mock vì chưa có nguồn kế hoạch thật.' };

/** Nhãn của ô KPI. Chỉ gắn khi trang trộn nguồn (`some`). */
export function kpiMockLabel(k: KpiValue, mode: MockMode): MockLabel | null {
  if (mode !== 'some') return null;
  if (isMock(k.source)) return VALUE_MOCK;
  return k.targetSource === 'mock' && k.target != null ? PLAN_MOCK : null;
}

/**
 * Nhãn của thẻ báo cáo. Chuỗi thực hiện mock: "Số mock". Chuỗi thực hiện TOS mà đang vẽ đường kế hoạch mock
 * (`targetSource` của KPI cùng `kpiCode`, contract mục 8): "KH mock".
 */
export function reportMockLabel(r: Report, mode: MockMode, compare: CompareMode, targetSource: string | null | undefined): MockLabel | null {
  if (mode !== 'some') return null;
  if (isMock(r.source)) return VALUE_MOCK;
  const drawsPlan = compare === 'plan' && r.series.some(s => s.role === 'compare');
  return drawsPlan && targetSource === 'mock' ? PLAN_MOCK : null;
}

/** Nhãn của một mục "Cần chú ý": như ô KPI, chỉ gắn khi trang trộn nguồn. */
export function alertMockLabel(a: Alert, mode: MockMode): MockLabel | null {
  return mode === 'some' && isMock(a.source) ? VALUE_MOCK : null;
}

/** Thẻ báo cáo có ít nhất một số để vẽ. Dùng chung cho thẻ (trạng thái "Chưa có dữ liệu") và cho cả trang. */
export function reportHasData(r: Report): boolean {
  if (r.kind === 'segments') return (r.groups ?? []).some(g => g.parts.some(p => p.value > 0));
  if (r.kind === 'calendar') return (r.calendar ?? []).length > 0;
  return r.series.some(s => s.data.some(v => v != null));
}

/**
 * Kỳ không có số nào: mọi KPI là null và mọi báo cáo trống. Từ phase 2, kỳ chưa có dữ liệu trả 200 rỗng thay cho 400,
 * nên trang hiện một khối "chưa có số liệu" gọn thay cho lưới ô "—" và thẻ trống.
 */
export function periodIsEmpty(d: { kpis: readonly KpiValue[]; reports: readonly Report[] }): boolean {
  return d.kpis.every(k => k.value == null) && !d.reports.some(reportHasData);
}

const VN_DATE_TIME = new Intl.DateTimeFormat('vi-VN', {
  timeZone: 'Asia/Ho_Chi_Minh', day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false,
});

/** "17/12/2026 15:05" theo giờ Việt Nam. Chuỗi không đọc được thì trả lại nguyên văn. */
export function vnDateTime(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  const p = Object.fromEntries(VN_DATE_TIME.formatToParts(d).map(x => [x.type, x.value]));
  return `${p['day']}/${p['month']}/${p['year']} ${p['hour']}:${p['minute']}`;
}

/** Dòng đầu màn Tổng quan và Sản lượng (contract v1.4 `lastSyncAt`): null nghĩa là chưa đồng bộ lần nào. */
export function lastSyncText(lastSyncAt: string | null | undefined): string {
  return lastSyncAt ? `Cập nhật lúc ${vnDateTime(lastSyncAt)}` : 'Chưa đồng bộ';
}
