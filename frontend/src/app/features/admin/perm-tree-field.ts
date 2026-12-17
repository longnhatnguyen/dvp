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
  protected readonly actions = computed(() => this.tree().actions);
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

  protected group(codes: readonly string[]): void {
    if (this.disabled() || !codes.length) return;
    this.permsChange.emit(toggleGroup(this.perms(), codes, this.index()));
  }
  protected column(m: PermModule, action: string): void {
    const codes = this.columnLeaves(m, action);
    if (this.disabled() || !codes.length) return;
    this.permsChange.emit(toggleColumn(this.perms(), codes, action, this.index()));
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
