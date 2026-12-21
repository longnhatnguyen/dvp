import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { Icon } from '../../shared/icon';
import { ADMIN_PERM_REASON, AdminApi, CONFLICT_MESSAGES, problemMessage, toProblem } from './admin-api';
import { AdminDialog } from './admin-dialog';
import { ADMIN_TARGET_REASON, adminTargetReadOnly, assignableOptions, sameUserContent, savedUserPermissions } from './admin-rules';
import { Department, Group, PERM, Position, Role, UserSummary, describePermissions, hasAdminPerm } from './admin.models';
import { TempPassword } from './temp-password';
import { TABS } from '../../core/tabs';
import { AdminPage, Visibility, computeVisibility, diffLabels, permissionsOf } from './visibility';
import { AUTO_REQUESTER } from '../sync/sync-schedule-rules';

const ADMIN_LABEL: Record<AdminPage, string> = {
  users: 'Tài khoản', groups: 'Nhóm', roles: 'Vai trò', org: 'Phòng ban, chức vụ', audit: 'Lịch sử đăng nhập, Nhật ký', settings: 'Cài đặt',
};
/** Trang của quyền `data.sync` (contract v1.9), cùng tên với menu. */
const SYNC_LABELS = ['Đồng bộ dữ liệu', 'Kỳ ghi nhận chuyến tàu'];
/** Contract v1.19 mục 20.5: quyền `data.targets`. */
const TARGETS_LABEL = 'Kế hoạch và định mức';

const USERNAME_RE = /^[a-z0-9._-]{3,32}$/;

type Field = 'userName' | 'fullName' | 'departmentCode' | 'positionCode' | 'roleIds';

/**
 * Tạo hoặc sửa một tài khoản. Lỗi hiện ngay dưới ô sai; lỗi chung nằm trên nút lưu (role="alert").
 * Tạo xong thì dialog chuyển sang bước hiện mật khẩu tạm, chỉ một lần.
 */
@Component({
  selector: 'app-user-form',
  imports: [AdminDialog, Icon, TempPassword],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './user-form.html',
  styleUrls: ['./admin-shared.scss', './user-form.scss'],
})
export class UserForm {
  /** null khi tạo mới. */
  readonly user = input<UserSummary | null>(null);
  readonly users = input.required<UserSummary[]>();
  readonly roles = input.required<Role[]>();
  readonly departments = input.required<Department[]>();
  /** v1.16 mục 18.4. null: không tải được danh mục chức vụ, ô chỉ đọc và không gửi `positionCode` (giữ nguyên). */
  readonly positions = input<Position[] | null>(null);
  /** v1.16 mục 18.5: để "Tài khoản này sẽ thấy" tính cả vai trò qua nhóm. null: không tải được, chỉ tính vai trò gán thẳng. */
  readonly groups = input<Group[] | null>(null);
  readonly selfUserName = input<string | null>(null);
  /** Người thao tác giữ vai trò hệ thống: mới được gán, gỡ vai trò có quyền quản trị (contract mục 6). */
  readonly actorSystem = input(false);
  /** Danh sách đang tải lại (vừa khoá, mở khoá, đặt lại mật khẩu): stamp lúc mở có thể đã cũ. */
  readonly listLoading = input(false);
  readonly closed = output<void>();
  /** Đã lưu: cha tải lại danh sách và báo kết quả. */
  readonly saved = output<{ user: UserSummary; created: boolean }>();
  /** Gặp concurrency_conflict: cha tải lại danh sách, form tự nạp lại khi có bản mới. */
  readonly stale = output<void>();

  private readonly api = inject(AdminApi);

  protected readonly userName = signal('');
  protected readonly fullName = signal('');
  protected readonly departmentCode = signal<string | null>(null);
  protected readonly positionCode = signal<string | null>(null);
  protected readonly roleIds = signal<string[]>([]);

  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly serverErrors = signal<Partial<Record<Field, string>>>({});
  protected readonly created = signal<{ user: UserSummary; password: string } | null>(null);
  /** Bản mới về khác bản đã nạp vào form: form đã nạp lại, báo cho người dùng. */
  protected readonly reloaded = signal<string | null>(null);

  /** Tài khoản đang giữ quyền admin:* mà mình không giữ vai trò hệ thống: chỉ xem (contract mục 6). */
  protected readonly readOnly = computed(() => {
    const u = this.user();
    return !!u && adminTargetReadOnly(savedUserPermissions(u, this.roles()), this.actorSystem());
  });
  protected readonly readOnlyReason = ADMIN_TARGET_REASON.user;

  protected readonly isEdit = computed(() => this.user() !== null);
  protected readonly isSelf = computed(() => !!this.user() && this.user()!.userName.toLowerCase() === this.selfUserName()?.toLowerCase());
  protected readonly heading = computed(() => {
    if (this.created()) return 'Đã tạo tài khoản';
    const u = this.user();
    if (!u) return 'Thêm tài khoản';
    return this.readOnly() ? `Tài khoản ${u.userName}` : `Sửa tài khoản ${u.userName}`;
  });

  protected readonly roleOptions = computed(() =>
    this.roles().map(r => ({
      ...r,
      summary: describePermissions(r.permissions),
      locked: !this.actorSystem() && hasAdminPerm(r.permissions),
    })),
  );
  protected readonly anyLocked = computed(() => this.roleOptions().some(r => r.locked));

  /** Chỉ phòng / chức vụ đang dùng, cộng giá trị đang lưu của tài khoản dù đã ngừng dùng (contract 18.3, 18.4). */
  protected readonly departmentOptions = computed(() => assignableOptions(this.departments(), this.user()?.department?.code ?? null));
  protected readonly positionOptions = computed(() => assignableOptions(this.positions() ?? [], this.user()?.position?.code ?? null));
  protected readonly groupNames = computed(() => (this.user()?.groups ?? []).map(g => g.name).join(', '));

  /** concurrencyStamp gửi lại khi PUT (contract mục 6): luôn đi cùng đúng bản đã nạp vào các ô. */
  private readonly stamp = signal<string | undefined>(undefined);

  private readonly selectedPerms = computed(() => {
    const ids = new Set(this.roleIds());
    return new Set(this.roles().filter(r => ids.has(r.id)).flatMap(r => r.permissions));
  });

  /** Quyền có từ nhóm của tài khoản (chỉ đọc ở form này, contract 18.5). */
  private readonly groupPerms = computed(() => {
    const mine = new Set((this.user()?.groups ?? []).map(g => g.id));
    const roleIds = (this.groups() ?? []).filter(g => mine.has(g.id)).flatMap(g => g.roles.map(r => r.id));
    return permissionsOf(roleIds, this.roles());
  });
  /** Quyền hiệu lực: vai trò gán thẳng cộng vai trò qua nhóm (contract 18.5 sửa 4.2). */
  private readonly effectivePerms = computed(() => new Set([...this.selectedPerms(), ...this.groupPerms()]));

  /** Contract mục 6: có vai trò chứa `hr.scope.own` thì phải có phòng ban. */
  protected readonly needsDepartment = computed(() => this.selectedPerms().has(PERM.scopeOwn) && !this.departmentCode());

  /** Tài khoản đang sửa là người cuối cùng còn hoạt động có vai trò hệ thống, nên không được bỏ vai trò đó. */
  protected readonly lastAdminBlocked = computed(() => {
    const u = this.user();
    if (!u) return false;
    const systemIds = new Set(this.roles().filter(r => r.system).map(r => r.id));
    const holders = this.users().filter(x => x.status !== 'disabled' && x.roles.some(r => systemIds.has(r.id)));
    const keepsSystem = this.roleIds().some(id => systemIds.has(id));
    return holders.length === 1 && holders[0].id === u.id && !keepsSystem;
  });

  // ----- Xem trước "tài khoản này sẽ thấy" (P1-9), tính thuần theo contract mục 4 -----
  protected readonly visibility = computed(() => computeVisibility(this.effectivePerms(), this.departmentCode()));
  private readonly savedVisibility = computed(() => {
    const u = this.user();
    if (!u) return null;
    const saved = new Set([...permissionsOf(u.roles.map(r => r.id), this.roles()), ...this.groupPerms()]);
    return computeVisibility(saved, u.department?.code ?? null);
  });
  protected readonly preview = computed(() => {
    const v = this.visibility();
    return { tabs: this.tabLabels(v, this.departmentCode()), admin: [...v.admin.map(a => ADMIN_LABEL[a]), ...(v.sync ? SYNC_LABELS : []), ...(v.targets ? [TARGETS_LABEL] : [])] };
  });
  protected readonly change = computed(() => {
    const before = this.savedVisibility();
    if (!before) return null;
    const flat = (v: Visibility, dept: string | null) => [
      ...this.tabLabels(v, dept),
      ...v.admin.map(a => `Quản trị ${ADMIN_LABEL[a].toLowerCase()}`),
      ...(v.sync ? SYNC_LABELS : []),
      ...(v.targets ? [TARGETS_LABEL] : []),
    ];
    const d = diffLabels(flat(before, this.user()?.department?.code ?? null), flat(this.visibility(), this.departmentCode()));
    const parts = [];
    if (d.added.length) parts.push(`thêm ${d.added.join(', ')}`);
    if (d.removed.length) parts.push(`mất ${d.removed.join(', ')}`);
    return parts.length ? parts.join('; ') : null;
  });

  private tabLabels(v: Visibility, deptCode: string | null): string[] {
    const dept = this.departments().find(d => d.code === deptCode)?.name;
    return v.tabs.map(id => {
      const label = TABS.find(t => t.id === id)?.label ?? id;
      if (id !== 'workforce') return label;
      return v.workforceScope === 'own' ? `${label} (chỉ phòng ${dept ?? 'của mình'})` : `${label} (mọi phòng)`;
    });
  }

  /** Danh sách nhóm không tải được: phần "sẽ thấy" chỉ tính vai trò gán thẳng, ghi rõ để không hiểu nhầm. */
  protected readonly groupsUnknown = computed(() => this.groups() === null && !!this.user()?.groups?.length);

  protected readonly selfLosesUsersPage = computed(() => this.isSelf() && !this.selectedPerms().has(PERM.adminUsers));

  protected readonly errors = computed<Partial<Record<Field, string>>>(() => {
    const server = this.serverErrors();
    const e: Partial<Record<Field, string>> = {};
    if (!this.isEdit()) {
      const n = this.userName();
      if (!n) e.userName = 'Nhập tên đăng nhập.';
      else if (!USERNAME_RE.test(n)) e.userName = 'Dài 3–32 ký tự, chỉ gồm chữ thường không dấu, số, dấu chấm, gạch dưới, gạch ngang.';
      else if (n === AUTO_REQUESTER) e.userName = 'Tên đăng nhập \'auto\' dành cho đồng bộ tự động.';
    }
    const name = this.fullName().trim();
    if (!name) e.fullName = 'Nhập họ và tên.';
    else if (name.length > 100) e.fullName = 'Họ và tên tối đa 100 ký tự.';
    if (this.roleIds().length === 0) e.roleIds = 'Chọn ít nhất một vai trò.';
    else if (this.lastAdminBlocked())
      e.roleIds = 'Không bỏ được vai trò hệ thống: đây là tài khoản quản trị cuối cùng còn hoạt động. Gán vai trò hệ thống cho người khác trước.';
    if (this.needsDepartment()) e.departmentCode = 'Vai trò đã chọn có phạm vi Nhân sự "chỉ phòng mình", nên cần chọn phòng ban.';
    for (const [k, v] of Object.entries(server)) if (v) e[k as Field] = v;
    return e;
  });

  protected readonly shownErrors = computed(() => {
    const e = this.errors();
    if (this.submitted()) return e;
    // Trước khi bấm lưu: chỉ báo những gì là hậu quả của lựa chọn vừa làm, không báo ô còn trống.
    const early: Partial<Record<Field, string>> = { ...this.serverErrors() };
    if (e.departmentCode) early.departmentCode = e.departmentCode;
    if (this.lastAdminBlocked()) early.roleIds = e.roleIds;
    return early;
  });

  private pendingReload = false;

  constructor() {
    // Nạp dữ liệu lúc mở; sau concurrency_conflict thì nạp lại khi danh sách mới về.
    // Mở form lúc danh sách đang tải lại thì bản đã nạp có thể đã cũ. Khi bản mới về: nội dung trùng thì chỉ nhận stamp
    // mới (giữ ô đang nhập); khác thì nạp lại toàn bộ. Không ghép stamp mới với nội dung cũ, kẻo lưu đè người khác.
    let loadedFrom: UserSummary | null | undefined;
    let refreshStamp = false;
    effect(() => {
      const u = this.user();
      const fullReload = loadedFrom === undefined || (this.pendingReload && u !== loadedFrom);
      if (!fullReload) {
        if (refreshStamp && u && loadedFrom && u !== loadedFrom) {
          refreshStamp = false;
          const before = loadedFrom;
          loadedFrom = u;
          if (sameUserContent(before, u)) {
            this.stamp.set(u.concurrencyStamp);
          } else {
            this.fill(u);
            this.reloaded.set('Tài khoản vừa được người khác sửa, đã tải lại. Hãy kiểm tra rồi làm lại.');
          }
        }
        return;
      }
      refreshStamp = untracked(() => this.listLoading());
      loadedFrom = u;
      this.pendingReload = false;
      this.fill(u);
    });
  }

  /** Nạp toàn bộ ô và stamp từ cùng một bản. */
  private fill(u: UserSummary | null): void {
    this.stamp.set(u?.concurrencyStamp);
    this.userName.set(u?.userName ?? '');
    this.fullName.set(u?.fullName ?? '');
    this.departmentCode.set(u?.department?.code ?? null);
    this.positionCode.set(u?.position?.code ?? null);
    this.roleIds.set(u?.roles.map(r => r.id) ?? []);
  }

  protected setUserName(v: string): void {
    this.userName.set(v.trim().toLowerCase());
    this.clearServer('userName');
  }
  protected setFullName(v: string): void {
    this.fullName.set(v);
    this.clearServer('fullName');
  }
  protected setDepartment(v: string): void {
    this.departmentCode.set(v || null);
    this.clearServer('departmentCode');
  }
  protected setPosition(v: string): void {
    this.positionCode.set(v || null);
    this.clearServer('positionCode');
  }
  protected toggleRole(id: string, on: boolean): void {
    if (this.readOnly() || this.roleOptions().find(r => r.id === id)?.locked) return;
    this.roleIds.update(ids => (on ? [...ids, id] : ids.filter(x => x !== id)));
    this.clearServer('roleIds');
  }

  protected async submit(): Promise<void> {
    if (this.busy() || this.readOnly()) return;
    this.submitted.set(true);
    this.formError.set(null);
    this.reloaded.set(null);
    const errs = this.errors();
    if (Object.keys(errs).length) {
      const first = (['userName', 'fullName', 'departmentCode', 'positionCode', 'roleIds'] as Field[]).find(f => errs[f]);
      document.getElementById(`uf-${first}`)?.focus();
      return;
    }
    this.busy.set(true);
    // Không đọc được danh mục chức vụ: không gửi `positionCode`, server giữ nguyên (contract 18.4).
    const body = {
      fullName: this.fullName().trim(),
      departmentCode: this.departmentCode(),
      roleIds: this.roleIds(),
      ...(this.positions() ? { positionCode: this.positionCode() } : {}),
    };
    try {
      const u = this.user();
      if (u) {
        const stamp = this.stamp();
        const user = await this.api.updateUser(u.id, stamp ? { ...body, concurrencyStamp: stamp } : body);
        this.saved.emit({ user, created: false });
      } else {
        const res = await this.api.createUser({ userName: this.userName(), ...body });
        this.created.set({ user: res.user, password: res.temporaryPassword });
        this.saved.emit({ user: res.user, created: true });
      }
    } catch (err) {
      const p = toProblem(err);
      const fieldErrors: Partial<Record<Field, string>> = {};
      for (const f of ['userName', 'fullName', 'departmentCode', 'positionCode', 'roleIds'] as Field[]) {
        const msgs = p.errors[f];
        if (msgs?.length) fieldErrors[f] = msgs.join(' ');
      }
      if (p.code === 'username_taken') fieldErrors.userName = CONFLICT_MESSAGES['username_taken'];
      this.serverErrors.set(fieldErrors);
      if (p.code === 'concurrency_conflict') {
        this.pendingReload = true;
        this.stale.emit();
      }
      if (!Object.keys(fieldErrors).length || p.status !== 400) {
        if (p.code !== 'username_taken')
          this.formError.set(p.status === 403 && this.touchesAdminRoles() ? ADMIN_PERM_REASON : problemMessage(p, 'Tài khoản này không còn tồn tại.'));
      }
    } finally {
      this.busy.set(false);
    }
  }

  /** Lần lưu này có gán hoặc gỡ vai trò mang quyền quản trị không. */
  private touchesAdminRoles(): boolean {
    const before = new Set(this.user()?.roles.map(r => r.id) ?? []);
    const after = new Set(this.roleIds());
    return this.roles().some(r => hasAdminPerm(r.permissions) && before.has(r.id) !== after.has(r.id));
  }

  private clearServer(f: Field): void {
    if (!this.serverErrors()[f]) return;
    const next = { ...this.serverErrors() };
    delete next[f];
    this.serverErrors.set(next);
  }
}
