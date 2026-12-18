import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../../shared/icon';
import { AdminApi, loadError, problemMessage, toProblem } from './admin-api';
import { AdminDialog } from './admin-dialog';
import { Role, actorIsSystem, describePermissions } from './admin.models';
import { PermModule, leavesOf, moduleCount, reportsOf, scopeOf } from './permission-tree';
import { adminTargetReadOnly } from './admin-rules';
import { RoleForm } from './role-form';

type DialogState = { kind: 'form'; roleId: string | null } | { kind: 'delete'; role: Role; error?: string };

/** Vai trò và ma trận quyền (contract mục 4, 6). Cần quyền admin:roles. */
@Component({
  selector: 'app-admin-roles-page',
  imports: [AdminDialog, Icon, RoleForm, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './roles-page.html',
  styleUrls: ['./admin-shared.scss', './roles-page.scss'],
})
export class AdminRolesPage {
  private readonly api = inject(AdminApi);

  protected readonly roles = this.api.rolesResource();
  private readonly me = this.api.meResource();
  protected readonly actorSystem = computed(() =>
    actorIsSystem(this.me.hasValue() ? this.me.value() : undefined, this.roles.hasValue() ? this.roles.value() : []),
  );
  protected readonly dialog = signal<DialogState | null>(null);
  protected readonly busy = signal(false);
  protected readonly notice = signal('');

  /** Cây quyền (contract v1.9 mục 6): cột của ma trận và danh mục cho form vai trò. */
  protected readonly tree = this.api.permissionsResource();
  /** Module có báo cáo (bỏ module "Đang phát triển"): mỗi module một cột. */
  protected readonly modules = computed(() =>
    this.tree.hasValue() ? this.tree.value().modules.filter(m => m.status === 'active' && leavesOf(reportsOf(m)).length) : [],
  );
  protected readonly dataPerms = computed(() =>
    this.tree.hasValue() ? this.tree.value().groups.flatMap(g => g.permissions).filter(p => !p.code.startsWith('admin:')) : [],
  );
  protected readonly admins = computed(() =>
    this.tree.hasValue() ? this.tree.value().groups.flatMap(g => g.permissions).filter(p => p.code.startsWith('admin:')) : [],
  );

  protected readonly list = computed(() =>
    this.roles.hasValue() ? [...this.roles.value()].sort((a, b) => Number(b.system) - Number(a.system)) : [],
  );
  protected readonly loadFailure = computed(() => {
    const err = this.roles.error();
    return err ? loadError(err) : null;
  });
  protected readonly formRole = computed(() => {
    const d = this.dialog();
    return d?.kind === 'form' && d.roleId ? (this.list().find(r => r.id === d.roleId) ?? null) : null;
  });

  protected summary(r: Role): string {
    return describePermissions(r.permissions);
  }

  protected has(r: Role, code: string): boolean {
    return r.permissions.includes(code);
  }

  /** Ô module của ma trận: số báo cáo được xem trên tổng, số báo cáo được xuất, phạm vi (Nhân sự). Null khi không có quyền nào. */
  protected cell(r: Role, m: PermModule): { view: string; export: string | null; scope: string | null } | null {
    const perms = new Set(r.permissions);
    if (!moduleCount(perms, m).on) return null;
    const reports = reportsOf(m);
    const views = reports.filter(x => x.permissions.some(p => p.action === 'view' && perms.has(p.code))).length;
    const exportable = reports.filter(x => x.permissions.some(p => p.action === 'export'));
    const exports = exportable.filter(x => x.permissions.some(p => p.action === 'export' && perms.has(p.code))).length;
    const scope = scopeOf(perms, m);
    return {
      view: `${views}/${reports.length}`,
      export: `${exports}/${exportable.length}`,
      scope: m.scope?.length ? (m.scope.find(s => s.code === scope)?.name ?? 'Chưa chọn phạm vi') : null,
    };
  }

  /**
   * Vai trò có quyền admin:* chỉ người giữ vai trò hệ thống mới xoá được (contract mục 6); form sửa ghi lý do.
   * Còn người dùng hoặc còn gắn với nhóm thì xoá bị 409 role_in_use (v1.16 mục 18.5): ẩn nút.
   */
  protected canDelete(r: Role): boolean {
    return !r.system && r.userCount === 0 && !r.groupCount && !adminTargetReadOnly(r.permissions, this.actorSystem());
  }

  protected open(state: DialogState): void {
    this.notice.set('');
    this.dialog.set(state);
  }

  protected onSaved(e: { role: Role; created: boolean }): void {
    this.dialog.set(null);
    this.roles.reload();
    this.notice.set(
      e.created
        ? `Đã tạo vai trò ${e.role.name}.`
        : `Đã lưu vai trò ${e.role.name}. Quyền mới có hiệu lực trong ≤ 1 phút.`,
    );
  }

  protected async remove(): Promise<void> {
    const d = this.dialog();
    if (d?.kind !== 'delete' || this.busy()) return;
    this.busy.set(true);
    try {
      await this.api.deleteRole(d.role.id);
      this.dialog.set(null);
      this.notice.set(`Đã xoá vai trò ${d.role.name}.`);
    } catch (err) {
      this.dialog.set({ ...d, error: problemMessage(toProblem(err), 'Vai trò này không còn tồn tại. Có thể người khác vừa xoá nó.') });
    } finally {
      this.busy.set(false);
      this.roles.reload();
    }
  }
}
