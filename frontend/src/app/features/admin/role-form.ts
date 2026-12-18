import { HttpResourceRef } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { Icon } from '../../shared/icon';
import { ADMIN_PERM_REASON, AdminApi, CONFLICT_MESSAGES, ROLE_CONFLICT, loadError, problemMessage, toProblem } from './admin-api';
import { AdminDialog } from './admin-dialog';
import { ADMIN_TARGET_REASON, adminTargetReadOnly, roleInGroupBlocked, sameRoleContent } from './admin-rules';
import { Role, SYSTEM_LOCKED } from './admin.models';
import { PermTreeField } from './perm-tree-field';
import { PermissionTree, indexTree, missingScope, toPayload, treeChanges, unknownCodes } from './permission-tree';

type Field = 'name' | 'description' | 'permissions';

/**
 * Tạo hoặc sửa vai trò: tên, mô tả, cây quyền 3 cấp (contract v1.9 mục 4, 6) lấy từ `GET /api/admin/permissions`.
 * Phạm vi Nhân sự chọn bằng radio nên không thể có cả `all` lẫn `own`.
 * Vai trò hệ thống luôn giữ Quản lý tài khoản và Quản lý vai trò (ô khoá, có ghi lý do).
 */
@Component({
  selector: 'app-role-form',
  imports: [AdminDialog, Icon, PermTreeField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './role-form.html',
  styleUrls: ['./admin-shared.scss', './role-form.scss'],
})
export class RoleForm {
  /** null khi tạo mới. */
  readonly role = input<Role | null>(null);
  readonly closed = output<void>();
  readonly saved = output<{ role: Role; created: boolean }>();
  /** Vai trò không còn (404) hoặc vừa đổi: cha tải lại danh sách. */
  readonly stale = output<void>();
  /** Người thao tác giữ vai trò hệ thống: mới được thêm, bỏ quyền admin:* (contract mục 6). */
  readonly actorSystem = input(false);
  /** Danh sách đang tải lại: stamp lúc mở có thể đã cũ. */
  readonly listLoading = input(false);
  /** Cây quyền, trang vai trò tải một lần cho cả ma trận và form. */
  readonly treeRes = input.required<HttpResourceRef<PermissionTree | undefined>>();
  protected readonly tree = computed(() => (this.treeRes().hasValue() ? this.treeRes().value()! : null));
  protected readonly treeFailure = computed(() => {
    const e = this.treeRes().error();
    return e ? loadError(e).message : null;
  });
  protected readonly index = computed(() => {
    const t = this.tree();
    return t ? indexTree(t) : null;
  });
  /** Nhóm ngoài cây báo cáo (Dữ liệu, Quản trị), lấy từ cây. */
  protected readonly dataGroup = computed(() => this.tree()?.groups.filter(g => !g.permissions.some(p => p.code.startsWith('admin:'))) ?? []);
  protected readonly adminGroup = computed(() => this.tree()?.groups.find(g => g.permissions.some(p => p.code.startsWith('admin:'))) ?? null);
  /** Mã đang lưu mà danh mục không còn: bỏ khi lưu, báo cho người dùng biết trước. */
  protected readonly unknown = computed(() => {
    const i = this.index();
    return i ? unknownCodes(this.perms(), i) : [];
  });
  /** Lỗi `errors.permissions` của server (400): mỗi luật một câu. */
  protected readonly permErrors = signal<string[]>([]);

  private readonly stamp = signal<string | undefined>(undefined);
  protected readonly adminLocked = computed(() => !this.actorSystem());
  /** Vai trò đang lưu có quyền admin:* mà mình không giữ vai trò hệ thống: cả vai trò chỉ xem (contract mục 6). */
  protected readonly readOnly = computed(() => {
    const r = this.role();
    return !!r && adminTargetReadOnly(r.permissions, this.actorSystem());
  });
  protected readonly readOnlyReason = ADMIN_TARGET_REASON.role;
  /** Bản mới về khác bản đã nạp vào form: form đã nạp lại, báo cho người dùng. */
  protected readonly reloaded = signal<string | null>(null);

  private readonly api = inject(AdminApi);

  protected readonly name = signal('');
  protected readonly description = signal('');
  protected readonly perms = signal<Set<string>>(new Set());
  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly serverErrors = signal<Partial<Record<Field, string>>>({});

  protected readonly isSystem = computed(() => !!this.role()?.system);
  /** Vai trò đang gắn với nhóm mà vừa thêm quyền quản trị: server sẽ trả 409 role_in_group (contract 18.5). */
  protected readonly inGroupBlocked = computed(() => roleInGroupBlocked(this.role(), this.perms()));
  protected readonly roleInGroupMessage = CONFLICT_MESSAGES['role_in_group'];
  protected readonly heading = computed(() => {
    const r = this.role();
    if (!r) return 'Thêm vai trò';
    return this.readOnly() ? `Vai trò ${r.name}` : `Sửa vai trò ${r.name}`;
  });
  /** Tóm tắt thay đổi so với bản đang lưu, hiện ngay trên nút lưu. */
  protected readonly changes = computed(() => {
    const r = this.role();
    const t = this.tree();
    if (!r || !t) return [];
    const out = treeChanges(t, new Set(r.permissions), this.perms());
    const gone = this.unknown();
    if (gone.length) out.push(`Bỏ mã không còn trong danh mục: ${gone.join(', ')}`);
    const name = this.name().trim();
    if (name !== r.name) out.push(`Đổi tên: ${r.name} → ${name}`);
    return out;
  });

  protected readonly errors = computed<Partial<Record<Field, string>>>(() => {
    const e: Partial<Record<Field, string>> = {};
    const n = this.name().trim();
    if (n.length < 2) e.name = 'Tên vai trò dài 2–64 ký tự.';
    else if (n.length > 64) e.name = 'Tên vai trò tối đa 64 ký tự.';
    if (this.description().trim().length > 200) e.description = 'Mô tả tối đa 200 ký tự.';
    const t = this.tree();
    const noScope = t ? missingScope(this.perms(), t) : [];
    if (noScope.length) e.permissions = `Quyền ${noScope.map(m => m.name).join(', ')} cần chọn phạm vi: tất cả phòng ban hoặc chỉ phòng mình.`;
    for (const [k, v] of Object.entries(this.serverErrors())) if (v) e[k as Field] = v;
    return e;
  });
  protected readonly shownErrors = computed(() => (this.submitted() ? this.errors() : this.serverErrors()));

  private pendingReload = false;

  constructor() {
    // Nạp lúc mở; sau concurrency_conflict thì nạp lại khi danh sách mới về.
    // Mở form lúc danh sách đang tải lại thì bản đã nạp có thể đã cũ. Khi bản mới về: nội dung trùng thì chỉ nhận stamp
    // mới (giữ ô đang nhập); khác thì nạp lại toàn bộ. Không ghép stamp mới với nội dung cũ, kẻo lưu đè người khác.
    let loadedFrom: Role | null | undefined;
    let refreshStamp = false;
    effect(() => {
      const r = this.role();
      const fullReload = loadedFrom === undefined || (this.pendingReload && r !== loadedFrom);
      if (!fullReload) {
        if (refreshStamp && r && loadedFrom && r !== loadedFrom) {
          refreshStamp = false;
          const before = loadedFrom;
          loadedFrom = r;
          if (sameRoleContent(before, r)) {
            this.stamp.set(r.concurrencyStamp);
          } else {
            this.fill(r);
            this.reloaded.set('Vai trò vừa được người khác sửa, đã tải lại. Hãy kiểm tra rồi làm lại.');
          }
        }
        return;
      }
      refreshStamp = untracked(() => this.listLoading());
      loadedFrom = r;
      this.pendingReload = false;
      this.fill(r);
    });
  }

  /** Nạp toàn bộ ô và stamp từ cùng một bản. */
  private fill(r: Role | null): void {
    this.stamp.set(r?.concurrencyStamp);
    this.name.set(r?.name ?? '');
    this.description.set(r?.description ?? '');
    this.perms.set(new Set(r?.permissions ?? []));
    this.permErrors.set([]);
  }

  /** Vai trò hệ thống luôn giữ quyền này: ô khoá ở trạng thái bật. */
  protected systemLocked(code: string): boolean {
    return this.isSystem() && SYSTEM_LOCKED.includes(code);
  }

  protected isLocked(code: string): boolean {
    return this.readOnly() || this.systemLocked(code) || (this.adminLocked() && code.startsWith('admin:'));
  }

  protected toggle(code: string, on: boolean): void {
    if (this.isLocked(code)) return;
    this.setPerms(
      (s => {
        const next = new Set(s);
        if (on) next.add(code);
        else next.delete(code);
        return next;
      })(this.perms()),
    );
  }

  /** Mọi thay đổi quyền đi qua đây: lỗi quyền của server cũ không còn đúng nữa. */
  protected setPerms(next: Set<string>): void {
    if (this.readOnly()) return;
    this.perms.set(next);
    this.permErrors.set([]);
    this.clearServer('permissions');
  }

  protected setName(v: string): void {
    this.name.set(v);
    this.clearServer('name');
  }
  protected setDescription(v: string): void {
    this.description.set(v);
    this.clearServer('description');
  }

  protected async submit(): Promise<void> {
    if (this.busy() || this.readOnly() || this.inGroupBlocked()) return;
    this.submitted.set(true);
    this.formError.set(null);
    this.reloaded.set(null);
    const errs = this.errors();
    const idx = this.index();
    if (errs.name || errs.description || errs.permissions || !idx) {
      document.getElementById(errs.name ? 'rf-name' : errs.description ? 'rf-description' : 'rf-perm-errors')?.focus();
      return;
    }
    const r = this.role();
    // Chỉ gửi mã có trong cây, theo thứ tự cây (contract v1.9 mục 6). Mã lạ đã báo ở "Trước khi lưu".
    const body = {
      name: this.name().trim(),
      description: this.description().trim(),
      permissions: toPayload(this.perms(), idx),
      ...(this.stamp() ? { concurrencyStamp: this.stamp() } : {}),
    };
    this.busy.set(true);
    try {
      const role = r ? await this.api.updateRole(r.id, body) : await this.api.createRole(body);
      this.saved.emit({ role, created: !r });
    } catch (err) {
      const p = toProblem(err);
      const fe: Partial<Record<Field, string>> = {};
      for (const f of ['name', 'description'] as Field[]) if (p.errors[f]?.length) fe[f] = p.errors[f].join(' ');
      // errors.permissions: mỗi luật một câu (contract v1.9 mục 6), hiện thành danh sách ngay trên cây quyền.
      const permErrors = p.errors['permissions'] ?? [];
      this.permErrors.set(permErrors);
      if (permErrors.length) fe.permissions = permErrors.join(' ');
      if (p.code === 'role_name_taken') fe.name = CONFLICT_MESSAGES['role_name_taken'];
      this.serverErrors.set(fe);
      if (fe.name) document.getElementById('rf-name')?.focus();
      else if (permErrors.length) setTimeout(() => document.getElementById('rf-perm-errors')?.focus());
      if (p.code === 'concurrency_conflict') {
        this.pendingReload = true;
        this.formError.set(ROLE_CONFLICT);
      } else if (p.code !== 'role_name_taken' && !(p.status === 400 && Object.keys(fe).length))
        this.formError.set(
          p.status === 403 && this.touchesAdminPerms()
            ? ADMIN_PERM_REASON
            : problemMessage(p, 'Vai trò này không còn tồn tại. Có thể người khác vừa xoá nó.'),
        );
      // temporary_password không do bản cũ: không tải lại danh sách. role_in_group: tải lại để biết số nhóm mới nhất.
      if (p.status === 404 || (p.status === 409 && p.code !== 'temporary_password')) this.stale.emit();
    } finally {
      this.busy.set(false);
    }
  }

  private touchesAdminPerms(): boolean {
    const before = new Set(this.role()?.permissions ?? []);
    const codes = new Set([...before, ...this.perms()].filter(c => c.startsWith('admin:')));
    return [...codes].some(c => before.has(c) !== this.perms().has(c));
  }

  private clearServer(f: Field): void {
    if (!this.serverErrors()[f]) return;
    const next = { ...this.serverErrors() };
    delete next[f];
    this.serverErrors.set(next);
  }
}
