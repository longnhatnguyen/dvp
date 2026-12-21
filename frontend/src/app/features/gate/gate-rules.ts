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
