import { Me } from '../../core/auth-rules';
import { vnDateTime } from '../../core/data-source';
import { TableModel, toSheet } from '../../shared/report-table';
import { toXlsx, xlsxFileName } from '../../shared/xlsx';

/**
 * Tải một bảng của màn Điều hành (danh sách tàu, xe quá chuẩn) thành file Excel, cùng dạng với thẻ báo cáo
 * (contract 17.4, v1.19 mục 20.4): tiêu đề, người xuất, thời gian xuất, nguồn số liệu, rồi bảng đúng các cột người xem thấy.
 */
export function downloadOpsTable(model: TableModel, title: string, me: Me | null, source: string): void {
  const now = new Date();
  const info: [string, string][] = [
    ['Người xuất', me ? `${me.fullName} (${me.userName})${me.department ? ' · ' + me.department.name : ''}` : '—'],
    ['Thời gian xuất', vnDateTime(now.toISOString())],
    ['Nguồn số liệu', source],
  ];
  const bytes = toXlsx(toSheet(model, { name: title, title: `${title} · Cảng Đình Vũ`, info }));
  const blob = new Blob([bytes as BlobPart], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = xlsxFileName(title, null, now);
  a.click();
  URL.revokeObjectURL(url);
}
