// Trạng thái số liệu của màn (contract v1.6: mọi số lấy từ TOS, không còn số mock) và dòng "Cập nhật lúc".
// Không phụ thuộc Angular để chạy spec bằng node:test.
import type { KpiValue, Report } from './models';

/** Thẻ báo cáo có ít nhất một số để vẽ. Dùng chung cho thẻ (trạng thái "Chưa có dữ liệu") và cho cả trang. */
export function reportHasData(r: Report): boolean {
  if (r.kind === 'segments') return (r.groups ?? []).some(g => g.parts.some(p => p.value > 0));
  if (r.kind === 'calendar') return (r.calendar ?? []).length > 0;
  return r.series.some(s => s.data.some(v => v != null));
}

/** Có quyền xuất Excel báo cáo này (contract v1.9 mục 8). API cũ chưa có `actions`: như trước, ai xem cũng tải được. */
export function canExport(r: Pick<Report, 'actions'>): boolean {
  return !r.actions || r.actions.includes('export');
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

/** "TOS · số liệu đến 17/12/2026 · đồng bộ lúc 17/12/2026 15:05": dòng "Nguồn số liệu" của file Excel tải về. */
export function exportSourceText(d: { dataAsOf: string; lastSyncAt?: string | null; compareLabel?: string }): string {
  const asOf = /^\d{4}-\d{2}-\d{2}$/.test(d.dataAsOf) ? d.dataAsOf.split('-').reverse().join('/') : d.dataAsOf;
  return ['Hệ thống TOS', `số liệu đến ${asOf}`, d.lastSyncAt ? `đồng bộ lúc ${vnDateTime(d.lastSyncAt)}` : 'chưa đồng bộ'].join(' · ');
}
