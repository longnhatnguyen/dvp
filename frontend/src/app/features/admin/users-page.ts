import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../../shared/icon';
import { AdminApi, fold, formatVnDateTime, loadError, problemMessage, toProblem } from './admin-api';
import { AdminDialog } from './admin-dialog';
import { ADMIN_TARGET_REASON, adminTargetReadOnly, matchUser, savedUserPermissions } from './admin-rules';
import { UserSummary, actorIsSystem } from './admin.models';
import { MenuItem, RowMenu } from './row-menu';
import { TempPassword } from './temp-password';
import { UserForm } from './user-form';

type Action = 'reset' | 'disable' | 'enable' | 'unlock';

type DialogState =
  | { kind: 'form'; userId: string | null }
  | { kind: Action; user: UserSummary; password?: string; error?: string };

const STATUS_LABEL = { active: 'Hoạt động', disabled: 'Đã khoá', locked: 'Tạm khoá' } as const;

/** Quản lý tài khoản (contract mục 6). Cần quyền admin:users. */
@Component({
  selector: 'app-admin-users-page',
  imports: [AdminDialog, Icon, RouterLink, RowMenu, TempPassword, UserForm],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './users-page.html',
  styleUrls: ['./admin-shared.scss', './users-page.scss'],
})
export class AdminUsersPage {
  private readonly api = inject(AdminApi);

  protected readonly me = this.api.meResource();
  protected readonly users = this.api.usersResource();
  protected readonly roles = this.api.rolesResource();
  protected readonly departments = this.api.departmentsResource();
  /** v1.16: chức vụ (lọc, form) và nhóm (để form tính quyền qua nhóm). Lỗi thì form vẫn mở, phần đó chỉ đọc. */
  protected readonly positions = this.api.positionsResource();
  protected readonly groups = this.api.groupsResource();

  protected readonly query = signal('');
  /** Lọc theo mã phòng / chức vụ (contract 18.6); rỗng = tất cả. Lọc tại chỗ vì danh sách đã tải đủ. */
  protected readonly deptFilter = signal('');
  protected readonly posFilter = signal('');
  protected readonly filtered = computed(() => !!(this.query() || this.deptFilter() || this.posFilter()));
  protected readonly dialog = signal<DialogState | null>(null);
  protected readonly busy = signal(false);
  protected readonly notice = signal('');
  protected readonly statusLabel = STATUS_LABEL;
  protected readonly formatTime = formatVnDateTime;

  /** userName của người đang đăng nhập; null khi chưa biết, lúc đó ẩn mọi thao tác có thể là tự khoá hoặc tự đặt lại. */
  protected readonly self = computed(() => (this.me.hasValue() ? this.me.value().userName.toLowerCase() : null));

  protected readonly actorSystem = computed(() =>
    actorIsSystem(this.me.hasValue() ? this.me.value() : undefined, this.roles.hasValue() ? this.roles.value() : []),
  );

  protected readonly list = computed(() => (this.users.hasValue() ? this.users.value() : []));
  protected readonly loadFailure = computed(() => {
    const err = this.users.error();
    return err ? loadError(err) : null;
  });

  protected readonly rows = computed(() => {
    const f = { query: fold(this.query()), department: this.deptFilter(), position: this.posFilter() };
    return this.list()
      .filter(u => matchUser(u, fold(`${u.userName} ${u.fullName}`), f))
      .sort((a, b) => a.fullName.localeCompare(b.fullName, 'vi'));
  });

  protected readonly summary = computed(() => {
    const all = this.list();
    const parts = [`${all.length} tài khoản`];
    const disabled = all.filter(u => u.status === 'disabled').length;
    const locked = all.filter(u => u.status === 'locked').length;
    if (disabled) parts.push(`${disabled} đã khoá`);
    if (locked) parts.push(`${locked} đang tạm khoá do nhập sai`);
    return parts.join(' · ');
  });

  /** Dữ liệu dialog tạo/sửa cần đủ vai trò và phòng ban; chức vụ, nhóm thì chỉ cần đã tải xong (lỗi cũng được). */
  protected readonly formReady = computed(
    () =>
      this.roles.hasValue() &&
      this.departments.hasValue() &&
      (this.positions.hasValue() || !!this.positions.error()) &&
      (this.groups.hasValue() || !!this.groups.error()),
  );
  protected readonly deptOptions = computed(() => (this.departments.hasValue() ? this.departments.value() : []));
  protected readonly posOptions = computed(() => (this.positions.hasValue() ? this.positions.value() : []));

  protected clearFilters(): void {
    this.query.set('');
    this.deptFilter.set('');
    this.posFilter.set('');
  }

  protected groupNames(u: UserSummary): string {
    return (u.groups ?? []).map(g => g.name).join(', ');
  }
  protected readonly formUser = computed(() => {
    const d = this.dialog();
    if (d?.kind !== 'form' || !d.userId) return null;
    return this.list().find(u => u.id === d.userId) ?? null;
  });

  /** Người cuối cùng còn hoạt động có vai trò hệ thống: khoá người này chắc chắn bị chặn (last_admin). */
  private readonly lastAdminId = computed(() => {
    if (!this.roles.hasValue()) return null;
    const systemIds = new Set(this.roles.value().filter(r => r.system).map(r => r.id));
    const holders = this.list().filter(u => u.status !== 'disabled' && u.roles.some(r => systemIds.has(r.id)));
    return holders.length === 1 ? holders[0].id : null;
  });

  protected readonly menus = computed(() => new Map(this.rows().map(u => [u.id, this.menuFor(u)])));
  protected readonly lockReason = ADMIN_TARGET_REASON.user;

  /**
   * Tài khoản đang giữ quyền admin:* mà người thao tác không giữ vai trò hệ thống: mọi thao tác ghi bị 403 (contract mục 6),
   * nên chỉ cho xem. Chưa tải xong vai trò thì chưa biết: `menuFor` ẩn mọi thao tác ghi trên menu cho tới khi biết.
   */
  private readonly lockedIds = computed(() => {
    if (!this.roles.hasValue()) return new Set<string>();
    const roles = this.roles.value();
    const system = this.actorSystem();
    return new Set(this.list().filter(u => adminTargetReadOnly(savedUserPermissions(u, roles), system)).map(u => u.id));
  });

  protected isLocked(u: UserSummary): boolean {
    return this.lockedIds().has(u.id);
  }

  /** "Nguyễn Văn A (tp.kythuat)": họ tên hay trùng, nên hộp xác nhận luôn kèm tên đăng nhập. */
  protected who(u: UserSummary): string {
    return `${u.fullName} (${u.userName})`;
  }

  protected roleNames(u: UserSummary): string {
    return u.roles.map(r => r.name).join(', ');
  }

  protected isSelf(u: UserSummary): boolean {
    return u.userName.toLowerCase() === this.self();
  }

  /** Thao tác chắc chắn bị chặn với chính mình, hoặc với tài khoản quản trị khi mình không giữ vai trò hệ thống, thì không hiện (P0-9). */
  private menuFor(u: UserSummary): MenuItem[] {
    if (this.isLocked(u)) return [{ id: 'edit', label: 'Xem thông tin', icon: 'adminPencil' }];
    const items: MenuItem[] = [{ id: 'edit', label: 'Sửa thông tin', icon: 'adminPencil' }];
    if (this.self() === null || !this.roles.hasValue() || this.isSelf(u)) return items;
    items.push({ id: 'reset', label: 'Đặt lại mật khẩu', icon: 'key' });
    if (u.status === 'locked') items.push({ id: 'unlock', label: 'Gỡ khoá tạm', icon: 'adminUnlock' });
    if (u.status === 'disabled') items.push({ id: 'enable', label: 'Mở khoá tài khoản', icon: 'adminUnlock' });
    else items.push({ id: 'disable', label: 'Khoá tài khoản', icon: 'lock', danger: true });
    return items;
  }

  protected onMenu(u: UserSummary, id: string): void {
    this.notice.set('');
    if (id === 'edit') this.dialog.set({ kind: 'form', userId: u.id });
    else this.dialog.set({ kind: id as Action, user: u });
  }

  protected openCreate(): void {
    this.notice.set('');
    this.dialog.set({ kind: 'form', userId: null });
  }

  protected isLastAdmin(u: UserSummary): boolean {
    return this.lastAdminId() === u.id;
  }

  protected onSaved(e: { user: UserSummary; created: boolean }): void {
    this.users.reload();
    if (!e.created) {
      this.dialog.set(null);
      this.notice.set(`Đã lưu thay đổi cho ${e.user.userName}. Quyền mới có hiệu lực trong ≤ 1 phút.`);
    } else {
      this.notice.set(`Đã tạo tài khoản ${e.user.userName}.`);
    }
  }

  protected async confirm(): Promise<void> {
    const d = this.dialog();
    if (!d || d.kind === 'form' || this.busy()) return;
    this.busy.set(true);
    this.dialog.set({ ...d, error: undefined });
    try {
      if (d.kind === 'reset') {
        const res = await this.api.resetPassword(d.user.id);
        this.dialog.set({ ...d, password: res.temporaryPassword });
        this.notice.set(`Đã đặt lại mật khẩu cho ${d.user.userName}.`);
      } else {
        await this.api.setDisabled(d.user.id, d.kind === 'disable');
        this.dialog.set(null);
        this.notice.set(
          d.kind === 'disable' ? `Đã khoá tài khoản ${d.user.userName}.`
          : d.kind === 'unlock' ? `Đã gỡ khoá tạm cho ${d.user.userName}.`
          : `Đã mở khoá tài khoản ${d.user.userName}.`,
        );
      }
      this.users.reload();
    } catch (err) {
      const p = toProblem(err);
      this.dialog.set({ ...d, error: problemMessage(p, 'Tài khoản này không còn tồn tại.') });
      if (p.status === 409 || p.status === 404) this.users.reload();
    } finally {
      this.busy.set(false);
    }
  }
}
