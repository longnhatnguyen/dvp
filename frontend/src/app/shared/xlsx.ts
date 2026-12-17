// Ghi file Excel .xlsx tối giản, không thư viện: 1 trang tính gồm phần đầu (tiêu đề, người xuất, thời gian, nguồn)
// và bảng kẻ ô (tiêu đề cột tô nền, số là số thật để tính toán được, dòng tổng đậm).
// .xlsx là gói zip các file XML; gói ở đây lưu thẳng (không nén), đủ cho bảng vài trăm dòng.
// Hàm thuần, không phụ thuộc Angular, để chạy spec bằng node:test.

export type XlsxCell = string | number | null;

export interface XlsxSheet {
  /** Tên trang tính; tối đa 31 ký tự, bỏ các ký tự Excel cấm. */
  name: string;
  /** Tiêu đề lớn ở dòng 1. Phần đầu không gộp ô để chữ dài tràn sang ô trống bên phải (ô gộp thì bị cắt). */
  title?: string;
  /** Các dòng thông tin dưới tiêu đề: [nhãn, giá trị], vd. ["Người xuất", "Nguyễn Văn A (nva)"]. */
  info?: [string, string][];
  header: string[];
  rows: XlsxCell[][];
  /** Dòng tổng cuối bảng, in đậm. */
  footer?: XlsxCell[];
}

const enc = new TextEncoder();

const CRC_TABLE = (() => {
  const t = new Uint32Array(256);
  for (let n = 0; n < 256; n++) {
    let c = n;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    t[n] = c >>> 0;
  }
  return t;
})();

export function crc32(data: Uint8Array): number {
  let c = 0xffffffff;
  for (const b of data) c = CRC_TABLE[(c ^ b) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

/** Gói zip không nén (method 0), tên file UTF-8. */
export function zipStore(files: { name: string; data: Uint8Array }[]): Uint8Array {
  const chunks: Uint8Array[] = [];
  const central: Uint8Array[] = [];
  let offset = 0;
  for (const f of files) {
    const name = enc.encode(f.name);
    const crc = crc32(f.data);
    const local = new DataView(new ArrayBuffer(30));
    local.setUint32(0, 0x04034b50, true);
    local.setUint16(4, 20, true);
    local.setUint16(6, 0x0800, true);
    local.setUint32(14, crc, true);
    local.setUint32(18, f.data.length, true);
    local.setUint32(22, f.data.length, true);
    local.setUint16(26, name.length, true);
    chunks.push(new Uint8Array(local.buffer), name, f.data);

    const dir = new DataView(new ArrayBuffer(46));
    dir.setUint32(0, 0x02014b50, true);
    dir.setUint16(4, 20, true);
    dir.setUint16(6, 20, true);
    dir.setUint16(8, 0x0800, true);
    dir.setUint32(16, crc, true);
    dir.setUint32(20, f.data.length, true);
    dir.setUint32(24, f.data.length, true);
    dir.setUint16(28, name.length, true);
    dir.setUint32(42, offset, true);
    central.push(new Uint8Array(dir.buffer), name);
    offset += 30 + name.length + f.data.length;
  }
  const dirSize = central.reduce((s, c) => s + c.length, 0);
  const end = new DataView(new ArrayBuffer(22));
  end.setUint32(0, 0x06054b50, true);
  end.setUint16(8, files.length, true);
  end.setUint16(10, files.length, true);
  end.setUint32(12, dirSize, true);
  end.setUint32(16, offset, true);
  const parts = [...chunks, ...central, new Uint8Array(end.buffer)];
  const out = new Uint8Array(parts.reduce((s, p) => s + p.length, 0));
  let at = 0;
  for (const p of parts) { out.set(p, at); at += p.length; }
  return out;
}

/** Thoát ký tự XML và bỏ ký tự điều khiển mà XML 1.0 không cho phép. */
export function xmlText(s: string): string {
  return s
    .replace(/[\u0000-\u0008\u000B\u000C\u000E-\u001F]/g, '')
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
}

/** Chỉ số cột 0-based → chữ cột Excel: 0 → A, 26 → AA. */
export function colName(i: number): string {
  let s = '';
  for (let n = i + 1; n > 0; n = Math.floor((n - 1) / 26)) s = String.fromCharCode(65 + ((n - 1) % 26)) + s;
  return s;
}

// Kiểu ô (cellXfs). Font: 0 thường, 1 đậm, 2 tiêu đề (đậm 14), 3 nhãn phần đầu (đậm). Fill 2: nền tiêu đề cột. Border 1: viền mảnh màu mặc định.
const S = { title: 1, label: 2, value: 3, head: 4, text: 5, int: 6, dec: 7, footText: 8, footInt: 9, footDec: 10 } as const;
const XF = (num: number, font: number, fill: number, border: number, wrap = false) =>
  `<xf numFmtId="${num}" fontId="${font}" fillId="${fill}" borderId="${border}" xfId="0" applyNumberFormat="1" applyFont="1" applyFill="1" applyBorder="1"${wrap ? ' applyAlignment="1"><alignment vertical="center" wrapText="1"/></xf>' : '/>'}`;
const STYLES = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
<fonts count="4"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="14"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts>
<fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FFE8EDF5"/><bgColor indexed="64"/></patternFill></fill></fills>
<borders count="2"><border><left/><right/><top/><bottom/><diagonal/></border><border><left style="thin"><color auto="1"/></left><right style="thin"><color auto="1"/></right><top style="thin"><color auto="1"/></top><bottom style="thin"><color auto="1"/></bottom><diagonal/></border></borders>
<cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
<cellXfs count="11"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>${[
  XF(0, 2, 0, 0), XF(0, 3, 0, 0), XF(0, 0, 0, 0), XF(0, 1, 2, 1, true),
  XF(0, 0, 0, 1), XF(3, 0, 0, 1), XF(4, 0, 0, 1),
  XF(0, 1, 2, 1), XF(3, 1, 2, 1), XF(4, 1, 2, 1),
].join('')}</cellXfs>
</styleSheet>`;

function cellXml(v: XlsxCell, ref: string, kind: 'head' | 'body' | 'foot'): string {
  const textStyle = kind === 'head' ? S.head : kind === 'foot' ? S.footText : S.text;
  if (typeof v === 'number' && Number.isFinite(v)) {
    const n = Math.round(v * 10000) / 10000;
    const style = Number.isInteger(n) ? (kind === 'foot' ? S.footInt : S.int) : kind === 'foot' ? S.footDec : S.dec;
    return `<c r="${ref}" s="${style}"><v>${n}</v></c>`;
  }
  // Ô trống vẫn ghi (có viền) để bảng liền khung.
  if (v == null || v === '' || typeof v === 'number') return `<c r="${ref}" s="${textStyle}"/>`;
  return strCell(v, ref, textStyle);
}

// Chuỗi ghi dạng inlineStr: Excel không bao giờ coi là công thức, nên không cần chặn chuỗi bắt đầu bằng "=".
function strCell(v: string, ref: string, style: number): string {
  return `<c r="${ref}" t="inlineStr" s="${style}"><is><t xml:space="preserve">${xmlText(v)}</t></is></c>`;
}

function sheetXml(sheet: XlsxSheet): string {
  const table: { cells: XlsxCell[]; kind: 'head' | 'body' | 'foot' }[] = [
    { cells: sheet.header, kind: 'head' },
    ...sheet.rows.map(cells => ({ cells, kind: 'body' as const })),
    ...(sheet.footer ? [{ cells: sheet.footer, kind: 'foot' as const }] : []),
  ];
  const width = Math.max(2, ...table.map(r => r.cells.length));
  const rows: string[] = [];
  let r = 0;
  if (sheet.title) {
    r++;
    rows.push(`<row r="${r}" ht="24" customHeight="1">${strCell(sheet.title, 'A' + r, S.title)}</row>`);
  }
  for (const [label, value] of sheet.info ?? []) {
    r++;
    rows.push(`<row r="${r}">${strCell(label, 'A' + r, S.label)}${strCell(value, 'B' + r, S.value)}</row>`);
  }
  if (r > 0) r++; // dòng trống ngăn phần đầu với bảng
  const headRow = r + 1;
  for (const row of table) {
    r++;
    const cells = Array.from({ length: width }, (_, ci) => cellXml(row.cells[ci] ?? null, colName(ci) + r, row.kind)).join('');
    rows.push(`<row r="${r}">${cells}</row>`);
  }
  // Độ rộng cột theo nội dung dài nhất của bảng (đếm theo chữ hiển thị), trong khoảng 10–60. Cột A tính cả nhãn phần đầu.
  const cols = Array.from({ length: width }, (_, i) => {
    const len = Math.max(
      ...(i === 0 ? (sheet.info ?? []).map(([l]) => l.length) : [0]),
      ...table.map(t => {
        const v = t.cells[i];
        return v == null ? 0 : typeof v === 'number' ? v.toLocaleString('vi-VN').length + 1 : v.length;
      }),
    );
    return `<col min="${i + 1}" max="${i + 1}" width="${Math.min(60, Math.max(10, len + 3))}" customWidth="1"/>`;
  }).join('');
  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
<sheetViews><sheetView workbookViewId="0"><pane ySplit="${headRow}" topLeftCell="A${headRow + 1}" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews>
<cols>${cols}</cols><sheetData>${rows.join('')}</sheetData></worksheet>`;
}

/** Tên trang tính hợp lệ: bỏ \ / ? * [ ] :, tối đa 31 ký tự, không rỗng. */
export function sheetName(name: string): string {
  return name.replace(/[\\/?*[\]:]/g, ' ').trim().slice(0, 31) || 'Sheet1';
}

export function toXlsx(sheet: XlsxSheet): Uint8Array {
  const file = (name: string, xml: string) => ({ name, data: enc.encode(xml) });
  return zipStore([
    file('[Content_Types].xml', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>`),
    file('_rels/.rels', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>`),
    file('xl/workbook.xml', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="${xmlText(sheetName(sheet.name))}" sheetId="1" r:id="rId1"/></sheets></workbook>`),
    file('xl/_rels/workbook.xml.rels', `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>`),
    file('xl/styles.xml', STYLES),
    file('xl/worksheets/sheet1.xml', sheetXml(sheet)),
  ]);
}

/** Tên file tải về dễ đọc: "<tên báo cáo> - <kỳ>.xlsx"; thay ký tự Windows cấm (\/:*?"<>|) bằng "-". */
export function xlsxFileName(title: string, period: string | null, exportedAt: Date): string {
  const p = period?.trim() || `${String(exportedAt.getDate()).padStart(2, '0')}-${String(exportedAt.getMonth() + 1).padStart(2, '0')}-${exportedAt.getFullYear()}`;
  const name = `${title.trim()} - ${p}`.replace(/[\\/:*?"<>|\u0000-\u001f]/g, '-').replace(/\s+/g, ' ').replace(/[. ]+$/, '');
  return `${name}.xlsx`;
}
