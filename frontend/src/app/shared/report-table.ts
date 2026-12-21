import { formatDate, formatNumber, formatSignedPercent, formatValue } from '../core/format';
import { Report, Series, ValueFormat } from '../core/models';
import { axisUnit, barLineSeries } from './report-rules';
import type { XlsxSheet } from './xlsx';

export interface TableColumn {
  label: string;
  numeric: boolean;
  /** Đơn vị chung của cả cột, ghi ở tiêu đề (bảng theo phòng): "tỷ đ". */
  unit?: string;
  /** Tiêu đề trong file Excel tải về khi khác tiêu đề hiển thị (file giữ số gốc, không quy đổi). */
  csv?: string;
}

export interface TableModel {
  columns: TableColumn[];
  /** text = hiển thị; raw = giá trị gốc cho file Excel và để sắp xếp. */
  rows: { text: string; raw: string | number | null }[][];
  /** Dòng Tổng, đứng cuối và không tham gia sắp xếp. */
  footer?: { text: string; raw: string | number | null }[];
  /** Bảng nhiều cột: cho sắp xếp theo cột, cột đầu đứng yên khi cuộn ngang. */
  sortable?: boolean;
  /** Ghi chú nhỏ dưới bảng. */
  footnote?: string;
}

type Cell = TableModel['rows'][number][number];

function text(value: string): Cell {
  return { text: value, raw: value };
}

function num(value: number | null | undefined, format: ValueFormat, decimals: number, unit: string): Cell {
  return { text: formatValue(value, format, decimals, unit), raw: value ?? null };
}

function seriesCell(report: Report, s: Series, v: number | null): Cell {
  return num(v, s.format ?? report.format, s.decimals ?? report.decimals, s.unit ?? report.unit);
}

/** Báo cáo lao động và quỹ lương theo phòng: mặc định mở dạng bảng (P0-6). */
export const DEPT_REPORT_ID = 'wf_dept';

function scaled(value: number | null | undefined, div: number, decimals: number): Cell {
  return { text: value == null ? '—' : formatNumber(value / div, decimals), raw: value ?? null };
}

/** Tổng của cột; cột mọi dòng đều trống thì null (ghi "—", không phải "0,00"). */
function sum(list: (number | null)[]): number | null {
  return list.some(v => v != null) ? list.reduce<number>((t, v) => t + (v ?? 0), 0) : null;
}

function roundTo(v: number, decimals: number): number {
  const f = 10 ** decimals;
  return Math.round(v * f) / f;
}

/** Cộng các số đã làm tròn như khi hiển thị có khác dòng Tổng (tính từ số thô, rồi làm tròn) không. */
function roundingDrift(list: (number | null)[], total: number | null, div: number, decimals: number): boolean {
  if (total == null) return false;
  const shownSum = list.reduce<number>((t, v) => t + (v == null ? 0 : roundTo(v / div, decimals)), 0);
  return roundTo(shownSum, decimals) !== roundTo(total / div, decimals);
}

/**
 * Bảng theo phòng: mỗi cột một đơn vị, ghi ở tiêu đề (quỹ lương tỷ đ, 2 chữ số thập phân; thu nhập triệu đ/người/tháng),
 * cộng dòng Tổng. Thu nhập bình quân của dòng Tổng tính gia quyền theo số người, không lấy trung bình cộng các phòng,
 * nên bằng ô KPI "Thu nhập bình quân" (= quỹ lương ÷ tổng người × tháng).
 * Tổng tính từ số thô; nếu cộng các số đã làm tròn ra số khác thì ghi chú dưới bảng (không xét cột thu nhập: là bình quân).
 */
function deptTable(report: Report): TableModel {
  const heads = report.series.find(s => s.role === 'actual')?.data ?? [];
  const money = report.series.filter(s => s.role === 'table' && s.format === 'currency');
  const pay = (money.find(s => s.name.startsWith('Quỹ lương')) ?? money[0])?.data ?? [];
  const income = (money.find(s => s.name.startsWith('Thu nhập')) ?? money[1])?.data ?? [];
  const totalPay = sum(pay);
  const totalHeads = sum(heads);
  const weighted = sum(heads.map((h, i) => (h == null || income[i] == null ? null : h * income[i]!)));
  const drift = roundingDrift(pay, totalPay, 1e9, 2) || roundingDrift(heads, totalHeads, 1, report.decimals);
  return {
    columns: [
      { label: 'Phòng/đội', numeric: false },
      { label: 'Quỹ lương', numeric: true, unit: 'tỷ đ', csv: 'Quỹ lương (VND)' },
      { label: 'Lao động', numeric: true, unit: report.unit, csv: `Lao động (${report.unit})` },
      { label: 'Thu nhập bình quân', numeric: true, unit: 'triệu đ/người/tháng', csv: 'Thu nhập bình quân (VND/người/tháng)' },
    ],
    rows: report.categories.map((c, i) => [
      text(c), scaled(pay[i], 1e9, 2), scaled(heads[i], 1, report.decimals), scaled(income[i], 1e6, 1),
    ]),
    footer: [
      text('Tổng'), scaled(totalPay, 1e9, 2), scaled(totalHeads, 1, report.decimals),
      scaled(totalHeads && weighted != null ? weighted / totalHeads : null, 1e6, 1),
    ],
    sortable: true,
    ...(drift ? { footnote: 'Số đã làm tròn; dòng Tổng tính từ số chưa làm tròn.' } : {}),
  };
}

/** Tiêu đề cột thời gian: "Ngày" hoặc "Tháng" theo trục (contract v1.7 mục 15.4). */
function axisLabel(report: Report): string {
  return axisUnit(report) === 'ngày' ? 'Ngày' : 'Tháng';
}

/** Bảng tương ứng với mọi biểu đồ — để đọc số chính xác và đảm bảo tiếp cận khi không xem được màu. */
export function buildTable(report: Report): TableModel {
  if (report.id === DEPT_REPORT_ID && report.kind === 'hbar') return deptTable(report);
  switch (report.kind) {
    case 'segments':
      return {
        columns: [{ label: 'Nhóm', numeric: false }, { label: 'Thành phần', numeric: false }, { label: 'Giá trị', numeric: true }, { label: 'Tỷ trọng', numeric: true }],
        rows: (report.groups ?? []).flatMap(g => {
          const total = g.parts.reduce((s, p) => s + p.value, 0);
          return g.parts.map(p => [
            text(g.label), text(p.name), num(p.value, 'number', 0, g.unit),
            num(total ? (p.value / total) * 100 : null, 'percent', 1, '%'),
          ]);
        }),
      };

    case 'calendar':
      return {
        columns: [{ label: 'Ngày', numeric: false }, { label: 'Sản lượng', numeric: true }],
        rows: (report.calendar ?? []).map(p => [text(formatDate(p.date)), num(p.value, report.format, report.decimals, report.unit)]),
      };

    // Contract v1.19: tỷ trọng theo hãng/nhóm. Cột "Tỷ trọng" tính trên tổng các mục có số, như thanh xếp hạng.
    case 'donut': {
      const actual = report.series.find(s => s.role === 'actual') ?? report.series[0];
      const others = report.series.filter(s => s !== actual);
      const total = (actual?.data ?? []).reduce<number>((t, v) => t + (v ?? 0), 0);
      return {
        columns: [
          { label: 'Hạng mục', numeric: false }, { label: report.unit || actual?.name || 'Giá trị', numeric: true },
          { label: 'Tỷ trọng', numeric: true }, ...others.map(s => ({ label: s.name, numeric: true })),
        ],
        rows: report.categories
          .map((c, i) => {
            const v = actual?.data[i] ?? null;
            if (v == null && others.every(s => s.data[i] == null)) return null;
            return [
              text(c), seriesCell(report, actual, v), num(v == null || !total ? null : (v / total) * 100, 'percent', 1, '%'),
              ...others.map(s => seriesCell(report, s, s.data[i])),
            ];
          })
          .filter((r): r is Cell[] => r !== null),
        sortable: true,
      };
    }

    // Contract v1.19: tỷ lệ lấp đầy (1 số) và các số đi kèm (series `table`, mỗi series 1 số).
    case 'gauge':
      return {
        columns: [{ label: 'Chỉ số', numeric: false }, { label: 'Giá trị', numeric: true }],
        rows: report.series
          .filter(s => s.data[0] != null || s.role === 'actual')
          // Dòng số đi kèm là số đếm (TEU, cont, xe): không thừa hưởng định dạng % của tỷ lệ.
          .map(s => [
            text(s.role === 'actual' ? report.title : s.name),
            s.role === 'actual' ? seriesCell(report, s, s.data[0] ?? null) : num(s.data[0] ?? null, s.format ?? 'number', s.decimals ?? 0, s.unit ?? ''),
          ]),
      };

    case 'bar-vs-line': {
      const { actual, comparison } = barLineSeries(report);
      if (!comparison) return buildTable({ ...report, kind: 'line' });
      return {
        columns: [
          { label: axisLabel(report), numeric: false }, { label: actual.name, numeric: true },
          { label: comparison.name, numeric: true }, { label: 'Tăng trưởng', numeric: true },
        ],
        rows: report.categories
          .map((c, i) => {
            const a = actual.data[i];
            const b = comparison.data[i];
            const ratio: Cell =
              a == null || b == null || b === 0 ? { text: '—', raw: null } : { text: formatSignedPercent((a / b - 1) * 100), raw: (a / b - 1) * 100 };
            return { has: a != null || b != null, row: [text(c), seriesCell(report, actual, a), seriesCell(report, comparison, b), ratio] };
          })
          .filter(r => r.has)
          .map(r => r.row),
      };
    }

    default: {
      const isMonthly = report.kind !== 'hbar' && report.kind !== 'bar';
      const columns: TableColumn[] = [
        { label: isMonthly ? axisLabel(report) : 'Hạng mục', numeric: false },
        ...report.series.map(s => ({ label: s.role === 'actual' && !isMonthly ? report.unit : s.name, numeric: true })),
      ];
      const withTotal = report.kind === 'stacked-bar';
      if (withTotal) columns.push({ label: 'Tổng', numeric: true });
      const rows = report.categories
        .map((c, i) => {
          const values = report.series.map(s => s.data[i]);
          if (values.every(v => v == null)) return null;
          const row = [text(c), ...report.series.map((s, j) => seriesCell(report, s, values[j]))];
          if (withTotal) row.push(num(values.reduce<number>((s, v) => s + (v ?? 0), 0), report.format, report.decimals, report.unit));
          return row;
        })
        .filter((r): r is Cell[] => r !== null);
      return { columns, rows };
    }
  }
}

/**
 * Bảng → trang tính Excel: phần đầu (tiêu đề, thông tin xuất) do nơi gọi truyền; tiêu đề cột kèm đơn vị, cột tỷ lệ
 * (ô hiển thị kết thúc bằng "%") ghi thêm "(%)"; số giữ nguyên giá trị gốc (không làm tròn theo hiển thị).
 */
export function toSheet(model: TableModel, head: Pick<XlsxSheet, 'name' | 'title' | 'info'>): XlsxSheet {
  const isPercent = (i: number) => model.rows.some(r => r[i]?.raw != null) && model.rows.every(r => r[i]?.raw == null || r[i].text.endsWith('%'));
  return {
    ...head,
    header: model.columns.map((c, i) => c.csv ?? (c.unit ? `${c.label} (${c.unit})` : c.numeric && isPercent(i) ? `${c.label} (%)` : c.label)),
    rows: model.rows.map(r => r.map(c => c.raw)),
    footer: model.footer?.map(c => c.raw),
  };
}
