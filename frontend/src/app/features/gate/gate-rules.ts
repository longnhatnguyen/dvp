// Luật thuần của màn Quản lý vào ra (contract v1.21). Không import Angular, để chạy spec bằng esbuild + node:test.

export type Gender = 'Nam' | 'Nữ';
export type Direction = 'in' | 'out';

/** Các trường lấy từ QR CCCD. Địa chỉ, số CMND cũ, ngày cấp bị bỏ ngay khi đọc (không giữ, không gửi). */
export interface CccdFields {
  idNumber: string;
  fullName: string;
  /** yyyy-MM-dd, rỗng nếu QR không có hoặc sai dạng. */
  dateOfBirth: string;
  gender: Gender | '';
}

export const ID_RE = /^\d{12}$/;

/** "ddMMyyyy" → "yyyy-MM-dd"; sai dạng hoặc ngày không có thật thì rỗng. */
export function qrDate(s: string): string {
  const m = /^(\d{2})(\d{2})(\d{4})$/.exec(s.trim());
  if (!m) return '';
  const [, d, mo, y] = m;
  const t = new Date(Date.UTC(+y, +mo - 1, +d));
  if (t.getUTCFullYear() !== +y || t.getUTCMonth() !== +mo - 1 || t.getUTCDate() !== +d) return '';
  return `${y}-${mo}-${d}`;
}

/**
 * QR CCCD gắn chip: "số CCCD|số CMND cũ|họ tên|ddMMyyyy ngày sinh|giới tính|địa chỉ|ddMMyyyy ngày cấp".
 * Trả null nếu không đúng khuôn (không phải QR CCCD).
 */
export function parseCccdQr(text: string): CccdFields | null {
  const parts = text.trim().split('|');
  if (parts.length < 5) return null;
  const idNumber = parts[0].trim();
  if (!ID_RE.test(idNumber)) return null;
  const fullName = parts[2].trim().replace(/\s+/g, ' ');
  if (!fullName) return null;
  const g = parts[4].trim().toLowerCase();
  const gender: Gender | '' = g === 'nam' ? 'Nam' : g === 'nữ' || g === 'nu' ? 'Nữ' : '';
  return { idNumber, fullName, dateOfBirth: qrDate(parts[3]), gender };
}

/** Bỏ dấu, chữ thường: để khớp nhãn dù OCR mất dấu. Giữ nguyên độ dài từng ký tự cơ sở. */
function fold(s: string): string {
  return s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[đĐ]/g, 'd').toLowerCase();
}

/** Chuỗi số OCR: O/o/Q/D → 0, I/l/| → 1. Chỉ dùng trong chuỗi đã là ứng viên số. */
function fixDigits(s: string): string {
  return s.replace(/\s/g, '').replace(/[OoQD]/g, '0').replace(/[Il|]/g, '1');
}

/**
 * Lấy các trường từ chữ OCR mặt trước CCCD. Trường nào không chắc thì bỏ (người dùng nhập tay).
 * Nhãn khớp không dấu ("Ho va ten", "Full name"...) vì OCR hay mất dấu.
 */
export function parseCccdOcr(text: string): Partial<CccdFields> {
  const lines = text.split(/\r?\n/).map(l => l.trim()).filter(Boolean);
  const folded = lines.map(fold);
  const out: Partial<CccdFields> = {};

  // Số CCCD: ưu tiên dòng có nhãn "Số"/"No", sau đó mọi dòng.
  const idLines = [...folded.keys()].sort((a, b) => +/\b(so|no)\b/.test(folded[b]) - +/\b(so|no)\b/.test(folded[a]));
  for (const i of idLines) {
    for (const m of lines[i].match(/[0-9OoQDIl|][0-9OoQDIl| ]{10,}[0-9OoQDIl|]/g) ?? []) {
      const v = fixDigits(m);
      if (ID_RE.test(v) && (m.match(/\d/g)?.length ?? 0) >= 6) { out.idNumber = v; break; }
    }
    if (out.idNumber) break;
  }

  // Họ tên: phần sau nhãn trên cùng dòng, hoặc dòng kế tiếp; phải viết hoa.
  const ni = folded.findIndex(l => /ho\s*va\s*ten|full\s*name/.test(l));
  if (ni >= 0) {
    const after = lines[ni].replace(/^.*(full\s*name|t[eê]n)\s*[:.]?/i, '');
    for (const cand of [after, lines[ni + 1] ?? '']) {
      const name = cand.replace(/[^\p{L}\s]/gu, ' ').replace(/\s+/g, ' ').trim();
      if (name.length >= 3 && name.includes(' ') && name === name.toUpperCase() && /\p{Lu}/u.test(name)) { out.fullName = name; break; }
    }
  }

  // Ngày sinh dd/mm/yyyy sau nhãn (cùng dòng hoặc dòng kế).
  const DATE = /(\d{1,2})\s*[/\-.]\s*(\d{1,2})\s*[/\-.]\s*(\d{4})/;
  const di = folded.findIndex(l => /ngay\s*sinh|date\s*of\s*birth/.test(l));
  if (di >= 0) {
    const tail = lines[di].slice(folded[di].search(/(sinh|birth)/) + 5);
    for (const l of [tail, lines[di + 1] ?? '']) {
      const m = DATE.exec(l.replace(/[OoQD]/g, '0').replace(/[Il|]/g, '1'));
      const v = m ? qrDate(m[1].padStart(2, '0') + m[2].padStart(2, '0') + m[3]) : '';
      if (v) { out.dateOfBirth = v; break; }
    }
  }

  // Giới tính: chỉ xét đoạn sau nhãn, trước "Quốc tịch" (vì có chữ "Việt Nam").
  const gi = folded.findIndex(l => /gioi\s*tinh|\bsex\b/.test(l));
  if (gi >= 0) {
    const seg = folded[gi].replace(/^.*?(gioi\s*tinh|\bsex\b)/, '').split(/quoc\s*tich|nationality/)[0];
    const m = /\b(nam|nu|male|female)\b/.exec(seg);
    if (m) out.gender = m[1] === 'nam' || m[1] === 'male' ? 'Nam' : 'Nữ';
  }
  return out;
}

/** Gợi ý hướng theo lượt cuối: vừa vào thì mặc định Ra, còn lại Vào. */
export function suggestDirection(last: { direction: Direction } | null): Direction {
  return last?.direction === 'in' ? 'out' : 'in';
}

/** Lỗi phía máy khách của form ghi lượt (server vẫn validate lại). */
export function validatePass(f: { idNumber: string; fullName: string }): Partial<Record<'idNumber' | 'fullName', string>> {
  const e: Partial<Record<'idNumber' | 'fullName', string>> = {};
  if (!ID_RE.test(f.idNumber.trim())) e.idNumber = 'Số CCCD gồm đúng 12 chữ số.';
  if (!f.fullName.trim()) e.fullName = 'Nhập họ tên.';
  return e;
}

/** 95 → "1 giờ 35 phút"; null → "—". */
export function formatStay(minutes: number | null): string {
  if (minutes == null || !Number.isFinite(minutes)) return '—';
  const m = Math.round(minutes);
  if (m < 60) return `${m} phút`;
  const h = Math.floor(m / 60), r = m % 60;
  return r ? `${h} giờ ${r} phút` : `${h} giờ`;
}
