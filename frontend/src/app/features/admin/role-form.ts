import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { Icon } from '../../shared/icon';
import { ADMIN_PERM_REASON, AdminApi, CONFLICT_MESSAGES, ROLE_CONFLICT, problemMessage, toProblem } from './admin-api';
import { AdminDialog } from './admin-dialog';
import { ADMIN_TARGET_REASON, adminTargetReadOnly, sameRoleContent } from './admin-rules';
import { PERM, PERMISSIONS, Role, SYSTEM_LOCKED } from './admin.models';

type Field = 'name' | 'description' | 'permissions';
export type WorkforceScope = 'none' | 'own' | 'all';

const KNOWN = new Set(PERMISSIONS.map(p => p.code));

function scopeOf(s: ReadonlySet<string>): WorkforceScope {
  return s.has(PERM.workforceAll) ? 'all' : s.has(PERM.workforceOwn) ? 'own' : 'none';
}

/**
 * Tạo hoặc sửa vai trò: tên, mô tả, quyền theo nhóm của contract mục 4.
 * Nhân sự & Lương chọn bằng radio nên không thể có cả `all` lẫn `own`.
 * Vai trò hệ thống luôn giữ Quản lý tài khoản và Quản lý vai trò (ô khoá, có ghi lý do).
 */
@Component({
  selector: 'app-role-form',
  imports: [AdminDialog, Icon],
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

  protected readonly screens = PERMISSIONS.filter(p => p.group === 'Màn hình');
  protected readonly admins = PERMISSIONS.filter(p => p.group === 'Quản trị');
  protected readonly dataPerms = PERMISSIONS.filter(p => p.group === 'Dữ liệu');
  protected readonly scopes: { id: WorkforceScope; label: string; hint: string }[] = [
    { id: 'none', label: 'Không', hint: 'Không thấy màn Nhân sự & Lương' },
    { id: 'own', label: 'Chỉ phòng mình', hint: 'Chỉ số người và lương của phòng ban gán cho tài khoản' },
    { id: 'all', label: 'Tất cả phòng ban', hint: 'Số người và lương của mọi phòng' },
  ];

  protected readonly name = signal('');
  protected readonly description = signal('');
  protected readonly perms = signal<Set<string>>(new Set());
  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly serverErrors = signal<Partial<Record<Field, string>>>({});

  protected readonly isSystem = computed(() => !!this.role()?.system);
  protected readonly heading = computed(() => {
    const r = this.role();
    if (!r) return 'Thêm vai trò';
    return this.readOnly() ? `Vai trò ${r.name}` : `Sửa vai trò ${r.name}`;
  });
  protected readonly scope = computed<WorkforceScope>(() => scopeOf(this.perms()));

  /** Tóm tắt thay đổi so với bản đang lưu, hiện ngay trên nút lưu. */
  protected readonly changes = computed(() => {
    const r = this.role();
    if (!r) return [];
    const before = new Set(r.permissions);
    const now = this.perms();
    const out: string[] = [];
    const added = PERMISSIONS.filter(p => p.group !== 'Nhân sự & Lương' && now.has(p.code) && !before.has(p.code)).map(p => p.name);
    const removed = PERMISSIONS.filter(p => p.group !== 'Nhân sự & Lương' && !now.has(p.code) && before.has(p.code)).map(p => p.name);
    if (added.length) out.push(`Thêm: ${added.join(', ')}`);
    if (removed.length) out.push(`Bỏ: ${removed.join(', ')}`);
    const label = (s: Set<string>) => this.scopes.find(x => x.id === scopeOf(s))!.label;
    if (scopeOf(before) !== scopeOf(now)) out.push(`Nhân sự & Lương: ${label(before)} → ${label(now)}`);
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
    this.perms.update(s => {
      const next = new Set(s);
      if (on) next.add(code);
      else next.delete(code);
      return next;
    });
    this.clearServer('permissions');
  }

  protected setScope(scope: WorkforceScope): void {
    if (this.readOnly()) return;
    this.perms.update(s => {
      const next = new Set(s);
      next.delete(PERM.workforceAll);
      next.delete(PERM.workforceOwn);
      if (scope === 'all') next.add(PERM.workforceAll);
      if (scope === 'own') next.add(PERM.workforceOwn);
      return next;
    });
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
    if (this.busy() || this.readOnly()) return;
    this.submitted.set(true);
    this.formError.set(null);
    this.reloaded.set(null);
    const errs = this.errors();
    if (errs.name || errs.description) {
      document.getElementById(errs.name ? 'rf-name' : 'rf-description')?.focus();
      return;
    }
    const r = this.role();
    const perms = this.perms();
    // Giữ nguyên mã quyền mà giao diện chưa biết, để lưu không làm mất quyền do server thêm sau.
    const body = {
      name: this.name().trim(),
      description: this.description().trim(),
      permissions: [...PERMISSIONS.map(p => p.code).filter(c => perms.has(c)), ...[...perms].filter(c => !KNOWN.has(c))],
      ...(this.stamp() ? { concurrencyStamp: this.stamp() } : {}),
    };
    this.busy.set(true);
    try {
      const role = r ? await this.api.updateRole(r.id, body) : await this.api.createRole(body);
      this.saved.emit({ role, created: !r });
    } catch (err) {
      const p = toProblem(err);
      const fe: Partial<Record<Field, string>> = {};
      for (const f of ['name', 'description', 'permissions'] as Field[]) if (p.errors[f]?.length) fe[f] = p.errors[f].join(' ');
      if (p.code === 'role_name_taken') fe.name = CONFLICT_MESSAGES['role_name_taken'];
      this.serverErrors.set(fe);
      if (fe.name) document.getElementById('rf-name')?.focus();
      if (p.code === 'concurrency_conflict') {
        this.pendingReload = true;
        this.formError.set(ROLE_CONFLICT);
      } else if (p.code !== 'role_name_taken' && !(p.status === 400 && Object.keys(fe).length))
        this.formError.set(
          p.status === 403 && this.touchesAdminPerms()
            ? ADMIN_PERM_REASON
            : problemMessage(p, 'Vai trò này không còn tồn tại. Có thể người khác vừa xoá nó.'),
        );
      // temporary_password không do bản cũ: không tải lại danh sách.
      if (p.status === 404 || (p.status === 409 && p.code !== 'temporary_password')) this.stale.emit();
    } finally {
      this.busy.set(false);
    }
  }

  private touchesAdminPerms(): boolean {
    const before = new Set(this.role()?.permissions ?? []);
    return this.admins.some(p => before.has(p.code) !== this.perms().has(p.code));
  }

  private clearServer(f: Field): void {
    if (!this.serverErrors()[f]) return;
    const next = { ...this.serverErrors() };
    delete next[f];
    this.serverErrors.set(next);
  }
}
