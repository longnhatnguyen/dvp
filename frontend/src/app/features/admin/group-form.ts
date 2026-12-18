import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { Icon } from '../../shared/icon';
import { AdminApi, CONFLICT_MESSAGES, GROUP_CONFLICT, fold, problemMessage, toProblem } from './admin-api';
import { AdminDialog } from './admin-dialog';
import { adminTargetReadOnly, sameGroupContent, savedUserPermissions } from './admin-rules';
import { Group, Role, RoleRef, UserStatus, UserSummary, describePermissions, hasAdminPerm } from './admin.models';

type Field = 'name' | 'description' | 'roleIds' | 'userIds';

/** Lý do khoá tài khoản quản trị trong danh sách thành viên (contract 18.5, chống leo thang). */
export const GROUP_ADMIN_MEMBER_REASON = 'Tài khoản có quyền quản trị: chỉ người giữ vai trò hệ thống mới thêm vào hoặc bỏ khỏi nhóm.';
const MAX_MEMBERS = 500;

interface MemberOption {
  id: string;
  userName: string;
  fullName: string;
  status: UserStatus;
  locked: boolean;
}

/**
 * Thêm hoặc sửa nhóm (contract v1.16 mục 18.5): tên, mô tả, vai trò của nhóm, thành viên.
 * Vai trò có quyền `admin:*` không gắn được vào nhóm. Danh sách vai trò / tài khoản không tải được (thiếu quyền đọc)
 * thì giữ nguyên phần đó theo bản đang lưu, chỉ sửa được phần còn lại.
 */
@Component({
  selector: 'app-group-form',
  imports: [AdminDialog, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './group-form.html',
  styleUrls: ['./admin-shared.scss', './user-form.scss', './group-form.scss'],
})
export class GroupForm {
  /** null khi tạo mới. */
  readonly group = input<Group | null>(null);
  readonly groups = input<readonly Group[]>([]);
  /** null: không đọc được danh sách vai trò (403 hoặc lỗi), phần vai trò chỉ đọc. */
  readonly roles = input<Role[] | null>(null);
  /** null: không đọc được danh sách tài khoản, chỉ bỏ được thành viên đang có. */
  readonly users = input<UserSummary[] | null>(null);
  readonly actorSystem = input(false);
  readonly listLoading = input(false);
  readonly closed = output<void>();
  readonly saved = output<{ group: Group; created: boolean }>();
  readonly stale = output<void>();

  private readonly api = inject(AdminApi);

  protected readonly name = signal('');
  protected readonly description = signal('');
  protected readonly roleIds = signal<string[]>([]);
  protected readonly userIds = signal<Set<string>>(new Set());
  protected readonly query = signal('');
  protected readonly onlySelected = signal(false);

  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly serverErrors = signal<Partial<Record<Field, string>>>({});
  protected readonly reloaded = signal<string | null>(null);
  private readonly stamp = signal<string | undefined>(undefined);

  protected readonly heading = computed(() => {
    const g = this.group();
    return g ? `Sửa nhóm ${g.name}` : 'Thêm nhóm';
  });

  /** Vai trò chọn được: cả danh mục nếu đọc được, không thì chỉ vai trò đang gắn (khoá). */
  protected readonly roleOptions = computed(() => {
    const roles = this.roles();
    if (!roles) return (this.group()?.roles ?? []).map((r: RoleRef) => ({ id: r.id, name: r.name, summary: '', admin: false, system: false, locked: true }));
    return roles.map(r => {
      const admin = hasAdminPerm(r.permissions);
      return { id: r.id, name: r.name, summary: describePermissions(r.permissions), admin, system: r.system, locked: admin && !this.roleIds().includes(r.id) };
    });
  });
  protected readonly anyAdminRole = computed(() => this.roleOptions().some(r => r.admin));

  /** Tài khoản đang giữ quyền admin:* (theo vai trò gán thẳng) mà mình không giữ vai trò hệ thống: không thêm/bỏ được. */
  private readonly lockedUsers = computed(() => {
    const users = this.users();
    const roles = this.roles();
    if (!users || !roles) return new Set<string>();
    const sys = this.actorSystem();
    return new Set(users.filter(u => adminTargetReadOnly(savedUserPermissions(u, roles), sys)).map(u => u.id));
  });

  protected readonly memberOptions = computed<MemberOption[]>(() => {
    const users = this.users();
    const base: { id: string; userName: string; fullName: string; status: UserStatus }[] = users ?? this.group()?.members ?? [];
    const locked = this.lockedUsers();
    // Không đọc được danh sách tài khoản: chỉ bỏ được người đang có (thêm lại cũng được, vì họ có sẵn trong bản lưu).
    return [...base]
      .sort((a, b) => a.fullName.localeCompare(b.fullName, 'vi'))
      .map(u => ({ id: u.id, userName: u.userName, fullName: u.fullName, status: u.status, locked: locked.has(u.id) }));
  });
  protected readonly visibleMembers = computed(() => {
    const q = fold(this.query());
    const sel = this.userIds();
    return this.memberOptions().filter(
      u => (!this.onlySelected() || sel.has(u.id)) && (!q || fold(`${u.userName} ${u.fullName}`).includes(q)),
    );
  });
  protected readonly lockedReason = GROUP_ADMIN_MEMBER_REASON;
  protected readonly anyLockedMember = computed(() => this.visibleMembers().some(u => u.locked));

  protected readonly errors = computed<Partial<Record<Field, string>>>(() => {
    const e: Partial<Record<Field, string>> = {};
    const n = this.name().trim();
    const self = this.group()?.id;
    if (n.length < 2 || n.length > 64) e.name = 'Tên nhóm dài 2–64 ký tự.';
    else if (this.groups().some(g => g.id !== self && fold(g.name) === fold(n))) e.name = CONFLICT_MESSAGES['group_name_taken'];
    if (this.description().trim().length > 200) e.description = 'Mô tả tối đa 200 ký tự.';
    if (this.userIds().size > MAX_MEMBERS) e.userIds = `Nhóm có tối đa ${MAX_MEMBERS} thành viên.`;
    return { ...e, ...this.serverErrors() };
  });
  protected readonly shownErrors = computed(() => (this.submitted() ? this.errors() : this.serverErrors()));

  private pendingReload = false;

  constructor() {
    // Như form tài khoản, vai trò: nạp lúc mở; sau concurrency_conflict nạp lại khi danh sách mới về.
    let loadedFrom: Group | null | undefined;
    let refreshStamp = false;
    effect(() => {
      const g = this.group();
      const fullReload = loadedFrom === undefined || (this.pendingReload && g !== loadedFrom);
      if (!fullReload) {
        if (refreshStamp && g && loadedFrom && g !== loadedFrom) {
          refreshStamp = false;
          const before = loadedFrom;
          loadedFrom = g;
          if (sameGroupContent(before, g)) this.stamp.set(g.concurrencyStamp);
          else {
            this.fill(g);
            this.reloaded.set('Nhóm vừa được người khác sửa, đã tải lại. Hãy kiểm tra rồi làm lại.');
          }
        }
        return;
      }
      refreshStamp = untracked(() => this.listLoading());
      loadedFrom = g;
      this.pendingReload = false;
      this.fill(g);
    });
  }

  private fill(g: Group | null): void {
    this.stamp.set(g?.concurrencyStamp);
    this.name.set(g?.name ?? '');
    this.description.set(g?.description ?? '');
    this.roleIds.set(g?.roles.map(r => r.id) ?? []);
    this.userIds.set(new Set(g?.members.map(m => m.id) ?? []));
  }

  protected isMember(id: string): boolean {
    return this.userIds().has(id);
  }

  protected setName(v: string): void {
    this.name.set(v);
    this.clearServer('name');
  }
  protected setDescription(v: string): void {
    this.description.set(v);
    this.clearServer('description');
  }
  protected toggleRole(id: string, on: boolean): void {
    if (this.roleOptions().find(r => r.id === id)?.locked) return;
    this.roleIds.update(ids => (on ? [...ids, id] : ids.filter(x => x !== id)));
    this.clearServer('roleIds');
  }
  protected toggleMember(m: MemberOption, on: boolean): void {
    if (m.locked) return;
    const next = new Set(this.userIds());
    if (on) next.add(m.id);
    else next.delete(m.id);
    this.userIds.set(next);
    this.clearServer('userIds');
  }

  protected async submit(): Promise<void> {
    if (this.busy()) return;
    this.submitted.set(true);
    this.formError.set(null);
    this.reloaded.set(null);
    const errs = this.errors();
    const first = (['name', 'description', 'userIds'] as Field[]).find(f => errs[f]);
    if (first) {
      document.getElementById(first === 'userIds' ? 'gf-search' : `gf-${first}`)?.focus();
      return;
    }
    const g = this.group();
    const body = {
      name: this.name().trim(),
      description: this.description().trim(),
      roleIds: this.roleIds(),
      userIds: [...this.userIds()],
      ...(this.stamp() ? { concurrencyStamp: this.stamp() } : {}),
    };
    this.busy.set(true);
    try {
      const saved = g ? await this.api.updateGroup(g.id, body) : await this.api.createGroup(body);
      this.saved.emit({ group: saved, created: !g });
    } catch (err) {
      const p = toProblem(err);
      const fe: Partial<Record<Field, string>> = {};
      for (const f of ['name', 'description', 'roleIds', 'userIds'] as Field[]) if (p.errors[f]?.length) fe[f] = p.errors[f].join(' ');
      if (p.code === 'group_name_taken') fe.name = CONFLICT_MESSAGES['group_name_taken'];
      if (p.code === 'group_admin_role') fe.roleIds = CONFLICT_MESSAGES['group_admin_role'];
      this.serverErrors.set(fe);
      if (fe.name) document.getElementById('gf-name')?.focus();
      if (p.code === 'concurrency_conflict') {
        this.pendingReload = true;
        this.formError.set(GROUP_CONFLICT);
      } else if (!fe.name && !fe.roleIds && !(p.status === 400 && Object.keys(fe).length)) {
        this.formError.set(
          p.status === 403 && p.code === 'forbidden' ? (p.title ?? GROUP_ADMIN_MEMBER_REASON) : problemMessage(p, 'Nhóm này không còn. Có thể người khác vừa xoá nó.'),
        );
      }
      if (p.status === 404 || p.code === 'concurrency_conflict' || p.code === 'group_admin_role') this.stale.emit();
    } finally {
      this.busy.set(false);
    }
  }

  private clearServer(f: Field): void {
    if (!this.serverErrors()[f]) return;
    const next = { ...this.serverErrors() };
    delete next[f];
    this.serverErrors.set(next);
  }
}

