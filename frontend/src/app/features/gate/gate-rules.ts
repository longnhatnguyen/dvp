// Luật thuần của màn Quản lý vào ra (contract v1.21). Không import Angular, để chạy spec bằng esbuild + node:test.

export type Gender = 'Nam' | 'Nữ';
export type Direction = 'in' | 'out';
/** v1.27: loại giấy của lượt. */
export type DocType = 'CCCD' | 'CMND';

/** Các trường lấy từ QR CCCD. Địa chỉ, số CMND cũ, ngày cấp bị bỏ ngay khi đọc (không giữ, không gửi). */
export interface CccdFields {
  idNumber: string;
  fullName: string;
  /** yyyy-MM-dd, rỗng nếu QR không có hoặc sai dạng. */
  dateOfBirth: string;
  gender: Gender | '';
}

export const ID_RE = /^\d{12}$/;
/** v1.27: CMND 9 số (cũ) hoặc 12 số (cấp 2012–2016). */
export const CMND_RE = /^(\d{9}|\d{12})$/;

/** Số giấy đúng dạng theo loại: CCCD đúng 12 số; CMND 9 hoặc 12 số. */
export function isIdNumber(id: string, docType: DocType): boolean {
  return (docType === 'CMND' ? CMND_RE : ID_RE).test(id);
}

/** Kết quả đọc chữ trên thẻ: thêm `docType` = `CMND` khi nhận ra tiêu đề CMND (không có = CCCD). */
export type CardFields = CccdFields & { docType: DocType };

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
 * Các ngày hợp lệ (yyyy-MM-dd) trong một dòng OCR, theo thứ tự xuất hiện. `loose`: nhận cả "13/021998" và 8 số liền
 * "13021998" (chỉ dùng cho dòng nhãn ngày sinh, tránh bắt nhầm dãy số khác).
 */
function ocrDates(line: string, loose: boolean): string[] {
  const s = line.replace(/[OoQD]/g, '0').replace(/[Il|]/g, '1');
  const re = loose
    ? /(\d{1,2})\s*[/\-.]\s*(\d{1,2})\s*[/\-.]?\s*(\d{4})|(?<!\d)(\d{2})(\d{2})(\d{4})(?!\d)/g
    : /(\d{1,2})\s*[/\-.]\s*(\d{1,2})\s*[/\-.]\s*(\d{4})/g;
  const out: string[] = [];
  const maxYear = new Date().getFullYear();
  for (const m of s.matchAll(re)) {
    const [d, mo, y] = m[1] ? [m[1], m[2], m[3]] : [m[4], m[5], m[6]];
    const v = qrDate(d.padStart(2, '0') + mo.padStart(2, '0') + y);
    // Năm vô lý ("13/0211998" → 1199) là OCR dính số: bỏ, để trống còn hơn điền sai. Ngày hết hạn (tương lai) vẫn giữ để lọc sau.
    if (v && +y >= 1900 && +y <= maxYear + 30) out.push(v);
  }
  return out;
}

/** Hôm nay theo giờ máy, dạng yyyy-MM-dd. */
function localToday(): string {
  const t = new Date();
  return `${t.getFullYear()}-${String(t.getMonth() + 1).padStart(2, '0')}-${String(t.getDate()).padStart(2, '0')}`;
}

/**
 * Lấy trường từ chữ OCR của nhiều bản ảnh cùng một thẻ (bản trước ưu tiên). Chỉ khi không bản nào đọc ra ngày sinh
 * theo nhãn, và chữ chắc là mặt trước, mới đoán ngày sinh là ngày đã qua sớm nhất trên thẻ (ngày hết hạn của thẻ còn
 * hạn ở tương lai, của thẻ hết hạn thì muộn hơn ngày sinh). Mặt trước = đã đọc ra họ tên (nhãn họ tên chỉ ở mặt trước)
 * và không có dòng chỉ mặt sau mới có: ngày cấp, "Nơi cư trú" (mặt sau thẻ 2024; thẻ chip cũ ghi "Nơi thường trú" ở mặt trước).
 */
export function parseCccdOcrAll(texts: string[]): Partial<CardFields> {
  const out = mergeOcr(...texts.map(parseCccdOcr));
  if (out.dateOfBirth || !out.fullName) return out;
  const back = texts.some(t => /date\s*of\s*issue|nam\s*cap\b|noi\s*cu\s*tru|date\s*,?\s*month\s*,?\s*year/.test(fold(t)));
  if (back) return out;
  const today = localToday();
  const guess = texts.flatMap(t => t.split(/\r?\n/).flatMap(l => ocrDates(l, false))).filter(d => d <= today).sort()[0];
  if (guess) out.dateOfBirth = guess;
  return out;
}

/**
 * Lấy các trường từ chữ OCR mặt trước CCCD. Trường nào không chắc thì bỏ (người dùng nhập tay).
 * Nhãn khớp không dấu ("Ho va ten", "Full name"...) vì OCR hay mất dấu.
 */
/** Chữ in hoa của tiêu đề thẻ, không bao giờ là họ tên. */
const HEADER_WORDS = /cong\s*hoa|chu\s*nghia|viet\s*nam|can\s*cuoc|cong\s*dan|socialist|republic|identity|doc\s*lap|hanh\s*phuc|giay\s*chung|^chung\s*minh\s*nhan\s*dan$/;
/**
 * Dòng tiêu đề CMND: sau khi bỏ dấu và ký tự rác, gần như chỉ còn "(GIẤY) CHỨNG MINH NHÂN DÂN" (cho phép tối đa 2 cụm rác
 * ≤2 chữ mỗi đầu). Khớp trọn dòng để họ tên kiểu "CHUNG MINH NHÂN" hay "TRẦN MINH NHÂN DÂN" không bị coi là tiêu đề.
 */
const CMND_TITLE = /^(?:[a-z]{1,2} ){0,2}(?:giay )?chung ?minh ?nhan ?dan(?: [a-z]{1,2}){0,2}$/;
/** Chữ chỉ thẻ Căn cước/CCCD mới có: thấy là không bao giờ là CMND. */
const CCCD_WORDS = /can\s*cuoc|citizen|identity/;

/**
 * Mặt trước CCCD hoặc CMND (v1.27). CMND: số 9 hoặc 12 chữ số sau "Số", nhãn "Họ tên" (tên dài xuống dòng),
 * "Sinh ngày 04-12-1993"; CMND 9 số không có giới tính. Không đọc "Nguyên quán", "Nơi ĐKHK thường trú" (không lưu địa chỉ).
 */
export function parseCccdOcr(text: string): Partial<CardFields> {
  const lines = text.split(/\r?\n/).map(l => l.trim()).filter(Boolean);
  const folded = lines.map(fold);
  const out: Partial<CardFields> = {};
  // CMND: có dòng tiêu đề CMND nằm trên dòng số giấy (họ tên luôn ở dưới số), và không có chữ của thẻ Căn cước.
  const titleAt = folded.findIndex(l => CMND_TITLE.test(l.replace(/[^a-z ]+/g, ' ').replace(/\s+/g, ' ').trim()));
  const numAt = lines.findIndex(l => (l.match(/\d/g)?.length ?? 0) >= 6);
  const cmnd = titleAt >= 0 && (numAt < 0 || titleAt < numAt) && !folded.some(l => CCCD_WORDS.test(l));
  if (cmnd) out.docType = 'CMND';
  const idOk = (s: string) => (cmnd ? CMND_RE : ID_RE).test(s);

  // Số CCCD: ưu tiên dòng có nhãn "Số"/"No", sau đó mọi dòng.
  const idLines = [...folded.keys()].sort((a, b) => +/\b(so|no)\b/.test(folded[b]) - +/\b(so|no)\b/.test(folded[a]));
  for (const i of idLines) {
    for (const m of lines[i].match(cmnd ? /[0-9OoQDIl|][0-9OoQDIl| ]{7,}[0-9OoQDIl|]/g : /[0-9OoQDIl|][0-9OoQDIl| ]{10,}[0-9OoQDIl|]/g) ?? []) {
      // Thử từng cụm (OCR hay dính rác "42 0340... II" quanh số), rồi cả chuỗi gộp (số bị tách "031 188 000 111").
      const hit = [...m.split(/\s+/), m].find(c => idOk(fixDigits(c)) && (c.match(/\d/g)?.length ?? 0) >= 6);
      if (hit) { out.idNumber = fixDigits(hit); break; }
    }
    if (out.idNumber) break;
  }

  // Họ tên: cụm chữ HOA dài nhất (≥2 từ, mỗi từ ≥2 chữ) ở phần sau nhãn hoặc dòng kế. Nhãn méo ("Hạ và ml nem")
  // vẫn khớp nhờ "h? va", "full", "name"; bỏ rác ký tự lẻ ("Ƒ 5 Z") quanh tên.
  // Tìm nhãn sau dòng số CCCD (tiêu đề thẻ "CỘNG HÒA... VIỆT NAM" ở trên cũng là chữ hoa), và loại cụm là chữ của tiêu đề.
  const idAt = out.idNumber ? lines.findIndex(l => fixDigits(l.replace(/\s+/g, '')).includes(out.idNumber!)) : -1;
  const ni = folded.findIndex((l, i) => i > idAt && (/\bh\S?\s*va\b|full\s*n|\bname\b/.test(l) || (cmnd && /\bh\S?\s*t\S?n\b/.test(l))));
  const nameFrom = (cand: string) => (cand.match(/\p{Lu}{2,}(?:[ \t]+\p{Lu}{2,})+/gu) ?? [])
    .filter(r => !HEADER_WORDS.test(fold(r)))
    .sort((a, b) => b.length - a.length)[0];
  const cands = ni >= 0 ? [lines[ni].replace(/^.*(full\s*\S*|name|t[eê]n)\s*[:.']?/i, ''), lines[ni + 1] ?? '']
    : idAt >= 0 ? [lines[idAt + 1] ?? '', lines[idAt + 2] ?? ''] : [];
  for (const [k, cand] of cands.entries()) {
    const name = nameFrom(cand);
    if (!name) continue;
    out.fullName = name.replace(/\s+/g, ' ');
    // CMND: tên dài xuống dòng; dòng kế chỉ toàn chữ HOA (bỏ rác 2 đầu) thì là phần còn lại của tên.
    const more = cmnd && k === 0 && ni >= 0 ? (lines[ni + 1] ?? '').replace(/^[^\p{L}]+|[^\p{L}]+$/gu, '') : '';
    if (/^\p{Lu}{2,}(?:\s+\p{Lu}{2,})*$/u.test(more) && !HEADER_WORDS.test(fold(more))) out.fullName += ' ' + more.replace(/\s+/g, ' ');
    break;
  }

  // Ngày sinh dd/mm/yyyy sau nhãn (cùng dòng hoặc dòng kế). OCR hay mất dấu "/" trước năm ("13/021998") hoặc mất hết ("13021998").
  // CMND ghi "Sinh ngày 04-12-1993".
  const di = folded.findIndex(l => /ngay\s*sinh|sinh\s*ngay|date\s*of\s*birth/.test(l));
  if (di >= 0) {
    const tail = lines[di].slice(folded[di].search(/(sinh|birth)/) + 5);
    for (const l of [tail, lines[di + 1] ?? '']) {
      const v = ocrDates(l, true)[0];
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

/** Gộp kết quả OCR của nhiều bản ảnh: trường đã có ở bản trước thì giữ, bản sau chỉ lấp trường còn thiếu. */
export function mergeOcr(...parts: Partial<CardFields>[]): Partial<CardFields> {
  const out: Partial<CardFields> = {};
  for (const p of parts) {
    for (const k of ['idNumber', 'fullName', 'dateOfBirth', 'gender', 'docType'] as const) {
      if (!out[k] && p[k]) (out as Record<string, string>)[k] = p[k]!;
    }
  }
  return out;
}

/** Gợi ý hướng theo lượt cuối: vừa vào thì mặc định Ra, còn lại Vào. */
export function suggestDirection(last: { direction: Direction } | null): Direction {
  return last?.direction === 'in' ? 'out' : 'in';
}

/** Lỗi phía máy khách của form ghi lượt (server vẫn validate lại). */
export function validatePass(f: { idNumber: string; fullName: string; docType?: DocType }): Partial<Record<'idNumber' | 'fullName', string>> {
  const e: Partial<Record<'idNumber' | 'fullName', string>> = {};
  const id = f.idNumber.trim();
  if (f.docType === 'CMND') {
    if (!CMND_RE.test(id)) e.idNumber = 'Số CMND gồm 9 hoặc 12 chữ số.';
  } else if (!ID_RE.test(id)) {
    e.idNumber = /^\d{9}$/.test(id) ? 'Số CCCD gồm đúng 12 chữ số. Số 9 chữ số là CMND: chọn CMND.' : 'Số CCCD gồm đúng 12 chữ số.';
  }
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
  idNumber: 'Số giấy', 'loại giấy': 'Loại giấy', fullName: 'Họ tên', dateOfBirth: 'Ngày sinh', gender: 'Giới tính', direction: 'Hướng', note: 'Ghi chú',
};

/**
 * Dòng thay đổi của API (`direction: 'in' → 'out'`) thành chữ cho người đọc (`Hướng: Vào → Ra`). Giá trị rỗng là "(trống)".
 * Khoá có thể có dấu cách, chữ có dấu (v1.27 `loại giấy: 'CCCD' → 'CMND'`).
 */
export function describeChange(change: string): string {
  const m = /^([^:']+): '([\s\S]*)' → '([\s\S]*)'$/.exec(change);
  if (!m) return change;
  const [, field, before, after] = m;
  const show = (v: string) => (field === 'direction' ? ({ in: 'Vào', out: 'Ra' } as Record<string, string>)[v] ?? v : v) || '(trống)';
  return `${CHANGE_LABELS[field] ?? field}: ${show(before)} → ${show(after)}`;
}
