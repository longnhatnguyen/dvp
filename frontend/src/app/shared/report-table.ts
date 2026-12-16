import { formatDate, formatSignedPercent, formatValue } from '../core/format';
import { CompareMode, Report, Series, ValueFormat } from '../core/models';

export interface TableColumn {
  label: string;
  numeric: boolean;
}

export interface TableModel {
  columns: TableColumn[];
  /** text = hiển thị; raw = giá trị gốc cho file CSV. */
  rows: { text: string; raw: string | number | null }[][];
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

/** Bảng tương ứng với mọi biểu đồ — để đọc số chính xác và đảm bảo tiếp cận khi không xem được màu. */
export function buildTable(report: Report, compare: CompareMode): TableModel {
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

    case 'waterfall': {
      const values = report.series[0].data;
      const revenue = values[0] ?? 0;
      return {
        columns: [{ label: 'Khoản mục', numeric: false }, { label: 'Giá trị', numeric: true }, { label: '% doanh thu', numeric: true }],
        rows: report.categories.map((c, i) => [
          text(c), num(values[i], report.format, report.decimals, report.unit),
          num(revenue ? (Math.abs(values[i] ?? 0) / revenue) * 100 : null, 'percent', 1, '%'),
        ]),
      };
    }

    case 'bar-vs-line': {
      const [actual, comparison] = report.series;
      const ratioLabel = compare === 'plan' ? `% ${comparison.name.toLowerCase()}` : 'Tăng trưởng';
      return {
        columns: [
          { label: 'Tháng', numeric: false }, { label: actual.name, numeric: true },
          { label: comparison.name, numeric: true }, { label: ratioLabel, numeric: true },
        ],
        rows: report.categories
          .map((c, i) => {
            const a = actual.data[i];
            const b = comparison.data[i];
            const ratio: Cell =
              a == null || b == null || b === 0
                ? { text: '—', raw: null }
                : compare === 'plan'
                  ? num((a / b) * 100, 'percent', 1, '%')
                  : { text: formatSignedPercent((a / b - 1) * 100), raw: (a / b - 1) * 100 };
            return { has: a != null || b != null, row: [text(c), seriesCell(report, actual, a), seriesCell(report, comparison, b), ratio] };
          })
          .filter(r => r.has)
          .map(r => r.row),
      };
    }

    default: {
      const isMonthly = report.kind !== 'hbar';
      const columns: TableColumn[] = [
        { label: isMonthly ? 'Tháng' : 'Hạng mục', numeric: false },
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

/** CSV có BOM để Excel đọc đúng tiếng Việt; số giữ nguyên giá trị gốc. */
export function toCsv(model: TableModel): string {
  const escape = (v: string | number | null) => {
    if (v == null) return '';
    let s = typeof v === 'number' ? String(Math.round(v * 100) / 100) : v;
    // Chặn CSV injection: Excel coi ô chữ bắt đầu bằng = + - @, tab hoặc CR là công thức.
    // Số âm vẫn giữ nguyên vì là kiểu number.
    if (typeof v === 'string' && /^[=+\-@\t\r]/.test(s)) s = `'${s}`;
    return /[",;\n\r]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
  };
  const lines = [model.columns.map(c => escape(c.label)).join(','), ...model.rows.map(r => r.map(c => escape(c.raw)).join(','))];
  return '﻿' + lines.join('\r\n');
}
