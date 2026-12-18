import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { Icon } from '../../shared/icon';
import { AdminApi, CONFLICT_MESSAGES, OrgKind, problemMessage, toProblem } from './admin-api';
import { AdminDialog } from './admin-dialog';
import { OrgItem } from './admin.models';

let nextId = 0;
const CODE_RE = /^[A-Z0-9_-]{2,16}$/;
type Field = 'code' | 'name';

const NOUN: Record<OrgKind, string> = { departments: 'phòng ban', positions: 'chức vụ' };
const TAKEN: Record<OrgKind, string> = { departments: 'department_code_taken', positions: 'position_code_taken' };

/**
 * Thêm hoặc sửa một phòng ban / chức vụ (contract v1.16 mục 18.3, 18.4). Mã không đổi sau khi tạo; không xoá,
 * chỉ ngừng dùng. Người đang thuộc mục ngừng dùng giữ nguyên.
 */
@Component({
  selector: 'app-org-form',
  imports: [AdminDialog, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-admin-dialog #dlg [heading]="heading()" [busy]="busy()" (closed)="closed.emit()">
      <form [id]="formId" class="form" novalidate (submit)="$event.preventDefault(); submit()">
        @if (item(); as it) {
          <div class="field">
            <span class="field__label">Mã</span>
            <p class="readonly" translate="no">{{ it.code }}</p>
          </div>
        } @else {
          <div class="field">
            <label for="of-code">Mã</label>
            <input id="of-code" class="input code" autocomplete="off" spellcheck="false" maxlength="16" autofocus
              [value]="code()" (input)="setCode($any($event.target).value)" [attr.aria-invalid]="!!shownErrors().code"
              aria-describedby="of-code-hint of-code-err" />
            <p class="field__hint" id="of-code-hint">2–16 ký tự A–Z, 0–9, _ hoặc -. Không đổi được sau khi tạo.</p>
            @if (shownErrors().code; as e) { <p class="field__error" id="of-code-err"><app-icon name="critical" [size]="16" />{{ e }}</p> }
          </div>
        }
        <div class="field">
          <label for="of-name">Tên</label>
          <input id="of-name" class="input" autocomplete="off" maxlength="100" [attr.autofocus]="item() ? '' : null"
            [value]="name()" (input)="setName($any($event.target).value)" [attr.aria-invalid]="!!shownErrors().name" aria-describedby="of-name-err" />
          @if (shownErrors().name; as e) { <p class="field__error" id="of-name-err"><app-icon name="critical" [size]="16" />{{ e }}</p> }
        </div>
        @if (item(); as it) {
          <label class="opt">
            <input type="checkbox" [checked]="active()" (change)="active.set($any($event.target).checked)" />
            <span>
              <span class="opt__name">Đang dùng</span>
              @if (!active() && it.userCount) {
                <span class="opt__hint">{{ it.userCount }} tài khoản đang thuộc {{ noun() }} này vẫn giữ nguyên; không gán thêm được.</span>
              }
            </span>
          </label>
        }
        <div aria-live="assertive">
          @if (formError(); as e) { <div class="alert" role="alert"><app-icon name="critical" [size]="18" /><p>{{ e }}</p></div> }
        </div>
      </form>
      <div actions>
        <button type="button" class="btn" (click)="dlg.close()" [disabled]="busy()">Huỷ</button>
        <button type="submit" [attr.form]="formId" class="btn btn--primary" [disabled]="busy() || (!!item() && !dirty())">
          {{ busy() ? 'Đang lưu…' : item() ? 'Lưu thay đổi' : 'Thêm ' + noun() }}
        </button>
      </div>
    </app-admin-dialog>
  `,
  styleUrls: ['./admin-shared.scss'],
  styles: `
    .form { display: grid; gap: 16px; }
    .code { text-transform: uppercase; font-family: ui-monospace, Consolas, monospace; }
    .readonly { margin: 0; padding: 9px 12px; border-radius: 8px; background: var(--surface-2); font-weight: 600; }
    .opt { display: flex; align-items: flex-start; gap: 10px; min-height: 40px; cursor: pointer; }
    .opt input { width: 18px; height: 18px; margin: 1px 0 0; flex: none; accent-color: var(--check); }
    .opt__name { display: block; font-size: 13px; font-weight: 600; }
    .opt__hint { display: block; font-size: 13px; color: var(--text-2); }
  `,
})
export class OrgForm implements OnInit {
  readonly kind = input.required<OrgKind>();
  /** null khi thêm mới. */
  readonly item = input<OrgItem | null>(null);
  /** Danh mục hiện có: để báo trùng tên trước khi gửi. */
  readonly items = input<readonly OrgItem[]>([]);
  readonly closed = output<void>();
  readonly saved = output<{ item: OrgItem; created: boolean }>();
  /** 404: mục không còn, cha tải lại danh mục. */
  readonly stale = output<void>();

  private readonly api = inject(AdminApi);
  protected readonly formId = `org-form-${++nextId}`;

  protected readonly code = signal('');
  protected readonly name = signal('');
  protected readonly active = signal(true);
  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly serverErrors = signal<Partial<Record<Field, string>>>({});

  protected readonly noun = computed(() => NOUN[this.kind()]);
  protected readonly heading = computed(() => {
    const it = this.item();
    return it ? `Sửa ${this.noun()} ${it.name}` : `Thêm ${this.noun()}`;
  });
  protected readonly dirty = computed(() => {
    const it = this.item();
    return !it || it.name !== this.name().trim() || it.active !== this.active();
  });

  protected readonly errors = computed(() => {
    const e: Partial<Record<Field, string>> = {};
    if (!this.item() && !CODE_RE.test(this.code())) e.code = 'Mã dài 2–16 ký tự, chỉ gồm A–Z, 0–9, _ hoặc -.';
    const n = this.name().trim();
    const self = this.item()?.code;
    if (!n) e.name = 'Nhập tên.';
    else if (n.length > 100) e.name = 'Tên tối đa 100 ký tự.';
    else if (this.items().some(i => i.code !== self && i.name.trim().toLocaleLowerCase('vi') === n.toLocaleLowerCase('vi')))
      e.name = `Đã có ${this.noun()} mang tên này.`;
    return { ...e, ...this.serverErrors() };
  });
  protected readonly shownErrors = computed(() => (this.submitted() ? this.errors() : this.serverErrors()));

  ngOnInit(): void {
    const it = this.item();
    if (it) {
      this.name.set(it.name);
      this.active.set(it.active);
    }
  }

  protected setCode(v: string): void {
    this.code.set(v.trim().toUpperCase());
    this.clearServer('code');
  }
  protected setName(v: string): void {
    this.name.set(v);
    this.clearServer('name');
  }

  protected async submit(): Promise<void> {
    if (this.busy()) return;
    this.submitted.set(true);
    this.formError.set(null);
    const errs = this.errors();
    if (errs.code || errs.name) {
      document.getElementById(errs.code ? 'of-code' : 'of-name')?.focus();
      return;
    }
    this.busy.set(true);
    const it = this.item();
    try {
      const saved = it
        ? await this.api.updateOrgItem(this.kind(), it.code, { name: this.name().trim(), active: this.active() })
        : await this.api.createOrgItem(this.kind(), { code: this.code(), name: this.name().trim() });
      this.saved.emit({ item: saved, created: !it });
    } catch (err) {
      const p = toProblem(err);
      const fe: Partial<Record<Field, string>> = {};
      for (const f of ['code', 'name'] as Field[]) if (p.errors[f]?.length) fe[f] = p.errors[f].join(' ');
      if (p.code === TAKEN[this.kind()]) fe.code = CONFLICT_MESSAGES[p.code];
      this.serverErrors.set(fe);
      if (fe.code) document.getElementById('of-code')?.focus();
      else if (fe.name) document.getElementById('of-name')?.focus();
      if (!Object.keys(fe).length) this.formError.set(problemMessage(p, `${this.noun()[0].toUpperCase()}${this.noun().slice(1)} này không còn. Đã tải lại danh mục.`));
      if (p.status === 404) this.stale.emit();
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
