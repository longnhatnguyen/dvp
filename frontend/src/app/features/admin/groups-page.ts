import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../../shared/icon';
import { AdminApi, loadError, problemMessage, toProblem } from './admin-api';
import { AdminDialog } from './admin-dialog';
import { Group, actorIsSystem } from './admin.models';
import { GroupForm } from './group-form';

/** `snapshot`: bản lúc mở form; nhóm bị xoá trong lúc sửa thì form giữ bản này ở dạng không lưu được (không thành "Thêm nhóm"). */
type DialogState = { kind: 'form'; group: Group | null } | { kind: 'delete'; group: Group; error?: string };

/** Nhóm người dùng (contract v1.16 mục 18.5). Cần quyền admin:groups. */
@Component({
  selector: 'app-admin-groups-page',
  imports: [AdminDialog, GroupForm, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './groups-page.html',
  styleUrls: ['./admin-shared.scss', './groups-page.scss'],
})
export class AdminGroupsPage {
  private readonly api = inject(AdminApi);

  protected readonly groups = this.api.groupsResource();
  // Vai trò và tài khoản cho form: admin:groups đọc được cả hai (contract 18.5).
  protected readonly roles = this.api.rolesResource();
  protected readonly users = this.api.usersResource();
  private readonly me = this.api.meResource();

  protected readonly actorSystem = computed(() =>
    actorIsSystem(this.me.hasValue() ? this.me.value() : undefined, this.roles.hasValue() ? this.roles.value() : []),
  );
  protected readonly dialog = signal<DialogState | null>(null);
  protected readonly busy = signal(false);
  protected readonly notice = signal('');

  protected readonly list = computed(() => (this.groups.hasValue() ? this.groups.value() : []));
  protected readonly loadFailure = computed(() => {
    const err = this.groups.error();
    return err ? loadError(err) : null;
  });
  /** Bản mới nhất của nhóm đang sửa; không còn trong danh sách (bị xoá) thì giữ bản lúc mở. */
  protected readonly formGroup = computed(() => {
    const d = this.dialog();
    if (d?.kind !== 'form' || !d.group) return null;
    return this.list().find(g => g.id === d.group!.id) ?? d.group;
  });
  protected readonly formGone = computed(() => {
    const d = this.dialog();
    return d?.kind === 'form' && !!d.group && this.groups.hasValue() && !this.list().some(g => g.id === d.group!.id);
  });
  protected readonly formReady = computed(() => this.roles.hasValue() && this.users.hasValue());
  protected readonly formFailed = computed(() => !!this.roles.error() || !!this.users.error());

  /** Sau 404, concurrency_conflict, group_admin_role: tải lại nhóm và vai trò (vai trò có thể vừa thêm quyền quản trị). */
  protected reloadForForm(): void {
    this.groups.reload();
    this.roles.reload();
  }

  protected roleNames(g: Group): string {
    return g.roles.map(r => r.name).join(', ');
  }

  /** "Nguyễn Văn A, Trần Thị B và 5 người khác". */
  protected memberLine(g: Group): string {
    const names = g.members.map(m => m.fullName);
    if (names.length <= 3) return names.join(', ');
    return `${names.slice(0, 2).join(', ')} và ${names.length - 2} người khác`;
  }

  protected open(state: DialogState): void {
    this.notice.set('');
    this.dialog.set(state);
  }

  protected onSaved(e: { group: Group; created: boolean }): void {
    this.dialog.set(null);
    this.groups.reload();
    this.notice.set(e.created ? `Đã tạo nhóm ${e.group.name}.` : `Đã lưu nhóm ${e.group.name}. Quyền mới có hiệu lực trong ≤ 1 phút.`);
  }

  protected async remove(): Promise<void> {
    const d = this.dialog();
    if (d?.kind !== 'delete' || this.busy()) return;
    this.busy.set(true);
    try {
      await this.api.deleteGroup(d.group.id);
      this.dialog.set(null);
      this.notice.set(`Đã xoá nhóm ${d.group.name}.`);
    } catch (err) {
      this.dialog.set({ ...d, error: problemMessage(toProblem(err), 'Nhóm này không còn. Có thể người khác vừa xoá nó.') });
    } finally {
      this.busy.set(false);
      this.groups.reload();
    }
  }
}
