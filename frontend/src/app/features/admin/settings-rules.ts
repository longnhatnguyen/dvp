// Luật thuần của màn Cài đặt bảo mật (contract v1.16 mục 18.1). Không import Angular.

export type SettingsField = 'sessionMinutes' | 'lockoutAttempts' | 'lockoutMinutes';

/** Miền của từng trường số, đúng bảng 18.1. */
export const SETTINGS_RANGES: Record<SettingsField, { min: number; max: number; unit: string }> = {
  sessionMinutes: { min: 15, max: 480, unit: 'phút' },
  lockoutAttempts: { min: 3, max: 10, unit: 'lần' },
  lockoutMinutes: { min: 5, max: 60, unit: 'phút' },
};

/** Số nguyên trong miền thì trả số, không thì câu lỗi. Ô trống, số thập phân, chữ đều là lỗi. */
export function parseSetting(field: SettingsField, raw: string): number | string {
  const { min, max, unit } = SETTINGS_RANGES[field];
  const v = raw.trim();
  if (!/^\d+$/.test(v)) return `Nhập số nguyên từ ${min} đến ${max} ${unit}.`;
  const n = Number(v);
  return n < min || n > max ? `Nhập số nguyên từ ${min} đến ${max} ${unit}.` : n;
}
