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
/** Chữ in hoa của tiêu đề thẻ, không bao giờ là họ tên. */
const HEADER_WORDS = /cong\s*hoa|chu\s*nghia|viet\s*nam|can\s*cuoc|cong\s*dan|socialist|republic|identity|doc\s*lap|hanh\s*phuc/;

export function parseCccdOcr(text: string): Partial<CccdFields> {
  const lines = text.split(/\r?\n/).map(l => l.trim()).filter(Boolean);
  const folded = lines.map(fold);
  const out: Partial<CccdFields> = {};

  // Số CCCD: ưu tiên dòng có nhãn "Số"/"No", sau đó mọi dòng.
  const idLines = [...folded.keys()].sort((a, b) => +/\b(so|no)\b/.test(folded[b]) - +/\b(so|no)\b/.test(folded[a]));
  for (const i of idLines) {
    for (const m of lines[i].match(/[0-9OoQDIl|][0-9OoQDIl| ]{10,}[0-9OoQDIl|]/g) ?? []) {
      // Thử từng cụm (OCR hay dính rác "42 0340... II" quanh số), rồi cả chuỗi gộp (số bị tách "031 188 000 111").
      const hit = [...m.split(/\s+/), m].find(c => ID_RE.test(fixDigits(c)) && (c.match(/\d/g)?.length ?? 0) >= 6);
      if (hit) { out.idNumber = fixDigits(hit); break; }
    }
    if (out.idNumber) break;
  }

  // Họ tên: cụm chữ HOA dài nhất (≥2 từ, mỗi từ ≥2 chữ) ở phần sau nhãn hoặc dòng kế. Nhãn méo ("Hạ và ml nem")
  // vẫn khớp nhờ "h? va", "full", "name"; bỏ rác ký tự lẻ ("Ƒ 5 Z") quanh tên.
  // Tìm nhãn sau dòng số CCCD (tiêu đề thẻ "CỘNG HÒA... VIỆT NAM" ở trên cũng là chữ hoa), và loại cụm là chữ của tiêu đề.
  const idAt = out.idNumber ? lines.findIndex(l => fixDigits(l.replace(/\s+/g, '')).includes(out.idNumber!)) : -1;
  const ni = folded.findIndex((l, i) => i > idAt && /\bh\S?\s*va\b|full\s*n|\bname\b/.test(l));
  const nameFrom = (cand: string) => (cand.match(/\p{Lu}{2,}(?:[ \t]+\p{Lu}{2,})+/gu) ?? [])
    .filter(r => !HEADER_WORDS.test(fold(r)))
    .sort((a, b) => b.length - a.length)[0];
  const cands = ni >= 0 ? [lines[ni].replace(/^.*(full\s*\S*|name|t[eê]n)\s*[:.']?/i, ''), lines[ni + 1] ?? '']
    : idAt >= 0 ? [lines[idAt + 1] ?? '', lines[idAt + 2] ?? ''] : [];
  for (const cand of cands) {
    const name = nameFrom(cand);
    if (name) { out.fullName = name.replace(/\s+/g, ' '); break; }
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
  const gi = folded.findIndex(l => /gioi\s*t?\S*nh|\bse[xc]\b/.test(l));
  if (gi >= 0) {
    const seg = folded[gi].replace(/^.*?(gioi\s*t?\S*nh|\bse[xc]\b)/, '').split(/quo|nation/)[0].replace(/viet\s*nam/g, '');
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

const CHANGE_LABELS: Record<string, string> = {
  idNumber: 'Số CCCD', fullName: 'Họ tên', dateOfBirth: 'Ngày sinh', gender: 'Giới tính', direction: 'Hướng', note: 'Ghi chú',
};

/** Dòng thay đổi của API (`direction: 'in' → 'out'`) thành chữ cho người đọc (`Hướng: Vào → Ra`). Giá trị rỗng là "(trống)". */
export function describeChange(change: string): string {
  const m = /^(\w+): '([\s\S]*)' → '([\s\S]*)'$/.exec(change);
  if (!m) return change;
  const [, field, before, after] = m;
  const show = (v: string) => (field === 'direction' ? ({ in: 'Vào', out: 'Ra' } as Record<string, string>)[v] ?? v : v) || '(trống)';
  return `${CHANGE_LABELS[field] ?? field}: ${show(before)} → ${show(after)}`;
}
