import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../../shared/icon';
import { AdminApi, SETTINGS_CONFLICT, formatVnDateTime, loadError, problemMessage, toProblem } from './admin-api';
import { SecuritySettings } from './admin.models';
import { SETTINGS_RANGES, SettingsField, parseSetting } from './settings-rules';

const FIELDS: SettingsField[] = ['sessionMinutes', 'lockoutAttempts', 'lockoutMinutes'];

/** Cài đặt bảo mật (contract v1.16 mục 18.1). Cần quyền admin:settings. */
@Component({
  selector: 'app-admin-settings-page',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './settings-page.html',
  styleUrls: ['./admin-shared.scss', './settings-page.scss'],
})
export class AdminSettingsPage {
  private readonly api = inject(AdminApi);
  protected readonly settings = this.api.settingsResource();
  protected readonly ranges = SETTINGS_RANGES;

  /** Giá trị ô nhập giữ dạng chuỗi để người dùng gõ tự do; kiểm khi lưu và khi rời ô. */
  protected readonly raw = signal<Record<SettingsField, string>>({ sessionMinutes: '', lockoutAttempts: '', lockoutMinutes: '' });
  protected readonly sliding = signal(true);
  /** Bản đã nạp vào form: so để biết có thay đổi, và cung cấp concurrencyStamp. */
  protected readonly loaded = signal<SecuritySettings | null>(null);

  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  protected readonly notice = signal('');
  protected readonly formError = signal<string | null>(null);
  protected readonly serverErrors = signal<Partial<Record<SettingsField | 'slidingSession', string>>>({});
  private pendingReload = false;

  protected readonly loadFailure = computed(() => {
    const err = this.settings.error();
    return err ? loadError(err) : null;
  });

  protected readonly lastChange = computed(() => {
    const s = this.loaded();
    if (!s?.updatedAt) return 'Đang dùng mặc định';
    return `Sửa lần cuối ${formatVnDateTime(s.updatedAt)}${s.updatedBy ? ` · ${s.updatedBy}` : ''}`;
  });

  protected readonly errors = computed(() => {
    const e: Partial<Record<SettingsField | 'slidingSession', string>> = {};
    for (const f of FIELDS) {
      const v = parseSetting(f, this.raw()[f]);
      if (typeof v === 'string') e[f] = v;
    }
    return { ...e, ...this.serverErrors() };
  });
  protected readonly shownErrors = computed(() => (this.submitted() ? this.errors() : this.serverErrors()));

  protected readonly dirty = computed(() => {
    const s = this.loaded();
    if (!s) return false;
    return s.slidingSession !== this.sliding() || FIELDS.some(f => this.raw()[f].trim() !== String(s[f]));
  });

  constructor() {
    // Nạp lúc có dữ liệu; sau khi lưu hoặc gặp concurrency_conflict thì nạp bản mới. Đang sửa dở thì không ghi đè.
    effect(() => {
      if (!this.settings.hasValue()) return;
      const s = this.settings.value();
      untracked(() => {
        if (this.loaded() && this.dirty() && !this.pendingReload) return;
        this.pendingReload = false;
        this.fill(s);
      });
    });
  }

  private fill(s: SecuritySettings): void {
    this.loaded.set(s);
    this.raw.set({ sessionMinutes: String(s.sessionMinutes), lockoutAttempts: String(s.lockoutAttempts), lockoutMinutes: String(s.lockoutMinutes) });
    this.sliding.set(s.slidingSession);
    this.serverErrors.set({});
    this.submitted.set(false);
  }

  protected setRaw(f: SettingsField, v: string): void {
    this.raw.update(r => ({ ...r, [f]: v }));
    this.notice.set('');
    if (this.serverErrors()[f]) {
      const next = { ...this.serverErrors() };
      delete next[f];
      this.serverErrors.set(next);
    }
  }

  protected setSliding(v: boolean): void {
    this.sliding.set(v);
    this.notice.set('');
  }

  protected reset(): void {
    const s = this.loaded();
    if (s) this.fill(s);
    this.formError.set(null);
  }

  protected async submit(): Promise<void> {
    const s = this.loaded();
    if (this.busy() || !s) return;
    this.submitted.set(true);
    this.formError.set(null);
    this.notice.set('');
    const errs = this.errors();
    const first = FIELDS.find(f => errs[f]);
    if (first) {
      document.getElementById(`st-${first}`)?.focus();
      return;
    }
    const num = (f: SettingsField) => parseSetting(f, this.raw()[f]) as number;
    this.busy.set(true);
    try {
      const saved = await this.api.updateSettings({
        sessionMinutes: num('sessionMinutes'),
        slidingSession: this.sliding(),
        lockoutAttempts: num('lockoutAttempts'),
        lockoutMinutes: num('lockoutMinutes'),
        concurrencyStamp: s.concurrencyStamp,
      });
      this.fill(saved);
      this.settings.set(saved);
      this.notice.set('Đã lưu. Áp dụng từ lần đăng nhập hoặc lần nhập sai kế tiếp.');
    } catch (err) {
      const p = toProblem(err);
      const fe: Partial<Record<SettingsField | 'slidingSession', string>> = {};
      for (const f of [...FIELDS, 'slidingSession'] as const) if (p.errors[f]?.length) fe[f] = p.errors[f].join(' ');
      this.serverErrors.set(fe);
      if (p.code === 'concurrency_conflict') {
        this.pendingReload = true;
        this.formError.set(SETTINGS_CONFLICT);
        this.settings.reload();
      } else if (!(p.status === 400 && Object.keys(fe).length)) {
        this.formError.set(problemMessage(p));
      }
    } finally {
      this.busy.set(false);
    }
  }
}
