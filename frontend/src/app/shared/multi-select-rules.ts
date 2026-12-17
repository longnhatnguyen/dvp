// Luật thuần của ô chọn nhiều mục theo nhóm (app-multi-select). Không phụ thuộc Angular.

export interface MsOption {
  value: string;
  label: string;
}

export interface MsGroup {
  label: string;
  options: readonly MsOption[];
}

export type GroupState = 'all' | 'some' | 'none';

function leaves(groups: readonly MsGroup[]): string[] {
  return groups.flatMap(g => g.options.map(o => o.value));
}

/**
 * Đọc giá trị kiểu `a,b,c` (URL, API). Mục khớp đúng một mục con thì giữ; mục là tiền tố trước dấu chấm
 * (`login` của URL cũ, contract mục 7) thì bung thành mọi mục con khớp. Mục lạ giữ nguyên để không âm thầm mất lọc.
 */
export function parseSelection(raw: string | null | undefined, groups: readonly MsGroup[]): Set<string> {
  const all = leaves(groups);
  const out = new Set<string>();
  for (const item of (raw ?? '').split(',').map(s => s.trim()).filter(Boolean)) {
    if (all.includes(item)) { out.add(item); continue; }
    const matched = all.filter(v => v.startsWith(item + '.'));
    if (matched.length) matched.forEach(v => out.add(v));
    else out.add(item);
  }
  return out;
}

/** Ghi lại theo thứ tự của cây. Chọn đủ mọi mục thì trả rỗng: bằng "không lọc", URL gọn hơn. */
export function serializeSelection(selected: ReadonlySet<string>, groups: readonly MsGroup[]): string {
  const all = leaves(groups);
  const known = all.filter(v => selected.has(v));
  const unknown = [...selected].filter(v => !all.includes(v));
  if (unknown.length === 0 && known.length === all.length) return '';
  return [...known, ...unknown].join(',');
}

/** Ô cha 3 trạng thái: cả nhóm, một phần, không mục nào. */
export function groupState(group: MsGroup, selected: ReadonlySet<string>): GroupState {
  const n = group.options.filter(o => selected.has(o.value)).length;
  return n === 0 ? 'none' : n === group.options.length ? 'all' : 'some';
}

/** Bấm ô cha: đang đủ thì bỏ cả nhóm; một phần hoặc chưa có thì chọn cả nhóm. */
export function toggleGroup(group: MsGroup, selected: ReadonlySet<string>): Set<string> {
  const next = new Set(selected);
  const on = groupState(group, selected) !== 'all';
  for (const o of group.options) on ? next.add(o.value) : next.delete(o.value);
  return next;
}

export function toggleOption(value: string, selected: ReadonlySet<string>): Set<string> {
  const next = new Set(selected);
  next.has(value) ? next.delete(value) : next.add(value);
  return next;
}

/** Chữ trên ô: "Mọi hành động" / tên mục khi chỉ chọn 1 / "N hành động". */
export function selectionLabel(selected: ReadonlySet<string>, groups: readonly MsGroup[], allLabel: string, noun: string): string {
  const all = leaves(groups);
  if (selected.size === 0 || (selected.size === all.length && all.every(v => selected.has(v)))) return allLabel;
  if (selected.size === 1) {
    const v = [...selected][0];
    return groups.flatMap(g => g.options).find(o => o.value === v)?.label ?? v;
  }
  return `${selected.size} ${noun}`;
}

export function sameSelection(a: ReadonlySet<string>, b: ReadonlySet<string>): boolean {
  return a.size === b.size && [...a].every(v => b.has(v));
}
