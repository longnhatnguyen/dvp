import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../../shared/icon';
import { AdminApi, loadError, problemMessage, toProblem } from './admin-api';
import { AdminDialog } from './admin-dialog';
import { Group, actorIsSystem } from './admin.models';
import { GroupForm } from './group-form';

type DialogState = { kind: 'form'; groupId: string | null } | { kind: 'delete'; group: Group; error?: string };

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
  // Vai trò và tài khoản cho form: cần thêm quyền đọc riêng (admin:users hoặc admin:roles). Không có thì form giữ nguyên phần đó.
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
  protected readonly formGroup = computed(() => {
    const d = this.dialog();
    return d?.kind === 'form' && d.groupId ? (this.list().find(g => g.id === d.groupId) ?? null) : null;
  });
  /** Form mở được khi vai trò và tài khoản đã tải xong hoặc đã lỗi (lỗi thì phần đó chỉ đọc). */
  protected readonly formReady = computed(
    () => (this.roles.hasValue() || !!this.roles.error()) && (this.users.hasValue() || !!this.users.error()),
  );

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
