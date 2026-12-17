import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '../../shared/icon';
import {
  PermModule, PermReport, PermissionTree, TreeIndex, Tri, applyToggle, leavesOf, missingScope, moduleCount, reportsOf, scopeOf,
  setScope, toggleColumn, toggleGroup, triState,
} from './permission-tree';

/**
 * Cây quyền của form vai trò (contract v1.9 mục 6): mỗi module một bảng, hàng là báo cáo, cột là thao tác.
 * Ô cấp module, màn và cột là tri-state, tick là chọn mọi mã lá `view` và `export` của nhánh đó.
 * Không giữ state riêng: nhận `perms`, phát Set mới qua `permsChange`.
 */
@Component({
  selector: 'app-perm-tree-field',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './perm-tree-field.html',
  styleUrl: './perm-tree-field.scss',
})
export class PermTreeField {
  readonly tree = input.required<PermissionTree>();
  readonly index = input.required<TreeIndex>();
  readonly perms = input.required<ReadonlySet<string>>();
  readonly disabled = input(false);
  /** Đã bấm lưu: hiện lỗi thiếu phạm vi ngay cả khi chưa đụng vào module đó. */
  readonly showErrors = input(false);
  readonly permsChange = output<Set<string>>();

  protected readonly reportsOf = reportsOf;
  protected readonly leavesOf = leavesOf;
  /** Cột thao tác theo thứ tự cây; cột "Đang phát triển" hiện mờ, không tick được. */
  /** Chỉ cột đang dùng được; cột "Đang phát triển" (Xem chi tiết) chỉ là một dãy ô tắt, không hiện. */
  protected readonly actions = computed(() => this.tree().actions.filter(a => a.status === 'active'));
  protected readonly missing = computed(() => new Set(missingScope(this.perms(), this.tree()).map(m => m.code)));

  protected tri(codes: readonly string[]): Tri {
    return triState(this.perms(), codes);
  }
  protected moduleLeaves(m: PermModule): string[] {
    return leavesOf(reportsOf(m));
  }
  protected columnLeaves(m: PermModule, action: string): string[] {
    return leavesOf(reportsOf(m), action);
  }
  protected leaf(r: PermReport, action: string): string | null {
    return r.permissions.find(p => p.action === action)?.code ?? null;
  }
  protected count(m: PermModule): string {
    const c = moduleCount(this.perms(), m);
    return `${c.on}/${c.total}`;
  }
  protected scope(m: PermModule): string | null {
    return scopeOf(this.perms(), m);
  }

  protected group(codes: readonly string[], el: HTMLInputElement): void {
    if (this.disabled() || !codes.length) return this.syncBox(el, this.tri(codes));
    this.emitAndSync(toggleGroup(this.perms(), codes, this.index()), codes, el);
  }
  protected column(m: PermModule, action: string, el: HTMLInputElement): void {
    const codes = this.columnLeaves(m, action);
    if (this.disabled() || !codes.length) return this.syncBox(el, this.tri(codes));
    this.emitAndSync(toggleColumn(this.perms(), codes, action, this.index()), codes, el);
  }

  /**
   * Trình duyệt tự đổi `checked` và xoá `indeterminate` khi bấm. Nếu trạng thái mới tính ra giống trạng thái cũ của binding
   * (vd cột Xuất "một phần" → bỏ hết: `checked` vẫn false), Angular không ghi lại DOM và ô hiện sai. Nên ghi thẳng DOM
   * theo trạng thái mới cho mọi ô tri-state.
   */
  private emitAndSync(next: Set<string>, codes: readonly string[], el: HTMLInputElement): void {
    this.permsChange.emit(next);
    this.syncBox(el, triState(next, codes));
  }
  private syncBox(el: HTMLInputElement, state: Tri): void {
    el.checked = state === 'all';
    el.indeterminate = state === 'some';
  }
  protected one(code: string, on: boolean): void {
    if (this.disabled()) return;
    this.permsChange.emit(applyToggle(this.perms(), [code], on, this.index()));
  }
  protected pickScope(m: PermModule, code: string | null): void {
    if (this.disabled()) return;
    this.permsChange.emit(setScope(this.perms(), m, code));
  }
}
