function iso(y: number, m: number, d: number): string {
  return new Date(Date.UTC(y, m - 1, d)).toISOString().slice(0, 10);
}

/** Nhận "17/12/2026", "17-12-2026", "17.12.2026" hoặc "2026-12-17". Ngày không có thật → null. */
export function parseDay(text: string): string | null {
  const t = text.trim();
  let y: number, m: number, d: number;
  let r = /^(\d{1,2})[/.\-](\d{1,2})[/.\-](\d{4})$/.exec(t);
  if (r) [d, m, y] = [+r[1], +r[2], +r[3]];
  else if ((r = /^(\d{4})-(\d{2})-(\d{2})$/.exec(t))) [y, m, d] = [+r[1], +r[2], +r[3]];
  else return null;
  const out = iso(y, m, d);
  return +out.slice(5, 7) === m && +out.slice(8, 10) === d ? out : null;
}
