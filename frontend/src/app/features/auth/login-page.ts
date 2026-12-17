import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, input, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { AuthService } from '../../core/auth';
import { Message, loginError, toProblem } from '../../core/auth-rules';
import { Icon } from '../../shared/icon';
import { PasswordField } from './password-field';
import { ThemeToggle } from '../../shared/theme-toggle';

/** Khoá localStorage giữ tên đăng nhập. Chỉ giữ tên, không giữ mật khẩu hay phiên. */
const REMEMBER_KEY = 'dvp.rememberedUser';

/**
 * Đăng nhập một bước (báo cáo UX mục 3.4). Không có "Ghi nhớ đăng nhập" (contract mục 2): phiên vẫn hết hạn trượt 60 phút.
 * "Nhớ tên đăng nhập" chỉ điền sẵn ô tên trên máy này, không đổi gì ở phiên.
 */
@Component({
  selector: 'app-login-page',
  imports: [ReactiveFormsModule, Icon, PasswordField, ThemeToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="auth-page">
      <app-theme-toggle />
      <section class="auth-card" aria-labelledby="login-title">
        <div class="auth-brand">
          <img src="logo.png" alt="" width="44" height="44" />
          <div><b>Cảng Đình Vũ</b><span>Dashboard điều hành</span></div>
        </div>
        <h1 id="login-title">Đăng nhập</h1>
        <p class="auth-lead">Dùng tài khoản do quản trị hệ thống cấp.</p>

        <div class="auth-main">
        <div role="alert">
          @if (error(); as e) {
            <div class="form-alert form-alert--critical">
              <app-icon name="critical" [size]="18" />
              <div><b>{{ e.title }}</b>@if (e.hint) { <p>{{ e.hint }}</p> }</div>
            </div>
          }
        </div>
        @if (expired()) {
          <div class="form-alert form-alert--info" role="status">
            <app-icon name="info" [size]="18" /><p>Phiên làm việc đã hết hạn. Vui lòng đăng nhập lại.</p>
          </div>
        }

        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <div class="field">
            <label class="field__label" for="login-user">Tên đăng nhập</label>
            <input #user id="login-user" class="input" formControlName="userName" name="username" autocomplete="username"
              autocapitalize="none" spellcheck="false" [attr.aria-invalid]="userError() ? 'true' : null"
              [attr.aria-describedby]="userError() ? 'login-user-error' : null" />
            @if (userError(); as msg) {
              <p class="field__error" id="login-user-error"><app-icon name="critical" [size]="16" />{{ msg }}</p>
            }
          </div>

          <app-password-field #password [control]="form.controls.password" inputId="login-password" label="Mật khẩu"
            autocomplete="current-password" [error]="passwordError()" />

          <label class="remember">
            <input type="checkbox" formControlName="remember" (change)="onRememberChange()" />
            Nhớ tên đăng nhập trên máy này
          </label>

          <button type="submit" class="btn btn--primary btn--block" [disabled]="submitting() || wait() !== null">
            {{ submitting() ? 'Đang đăng nhập…' : wait() !== null ? 'Thử lại sau ' + waitText() : 'Đăng nhập' }}
          </button>
          <!-- Không đọc từng giây: chỉ báo một lần khi hết thời gian chờ. -->
          <span class="sr-only" aria-live="polite">{{ unlockedNote() }}</span>
        </form>
        </div>

        <p class="auth-foot">Quên mật khẩu? Liên hệ quản trị hệ thống để được cấp mật khẩu tạm.</p>
      </section>
    </main>
  `,
})
export class LoginPage {
  /** Query `?returnUrl=`, kiểm lại bằng safeReturnUrl trước khi dùng. */
  readonly returnUrl = input<string>();
  /** Query `?reason=expired` (contract mục 10). Giá trị lạ thì bỏ qua. */
  readonly reason = input<string>();

  private readonly auth = inject(AuthService);

  protected readonly form = new FormGroup({
    userName: new FormControl('', { nonNullable: true }),
    password: new FormControl('', { nonNullable: true }),
    remember: new FormControl(false, { nonNullable: true }),
  });
  protected readonly submitting = signal(false);
  protected readonly error = signal<Message | null>(null);
  protected readonly userError = signal<string | null>(null);
  protected readonly passwordError = signal<string | null>(null);
  /** Câu "phiên hết hạn" chỉ hiện tới lần thử đăng nhập đầu tiên. */
  private readonly tried = signal(false);
  protected readonly expired = computed(() => this.reason() === 'expired' && !this.tried());

  /**
   * Có `retryAfterSeconds` thì khoá nút và đếm ngược (review CR7, mục 7). `locked_out` chỉ khoá đúng tên đăng nhập đó,
   * để người khác vẫn đăng nhập được trên cùng máy; `rate_limited` tính theo IP nên khoá mọi tên.
   */
  private readonly lock = signal<{ until: number; userName: string | null } | null>(null);
  private readonly now = signal(Date.now());
  private readonly typedUser = toSignal(this.form.controls.userName.valueChanges, { initialValue: '' });
  protected readonly wait = computed(() => {
    const l = this.lock();
    if (!l || this.now() >= l.until) return null;
    if (l.userName !== null && l.userName !== this.typedUser().trim()) return null;
    return Math.ceil((l.until - this.now()) / 1000);
  });
  protected readonly waitText = computed(() => {
    const s = this.wait() ?? 0;
    return s < 60 ? `${s} giây` : `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  });
  protected readonly unlockedNote = signal('');
  private timer: ReturnType<typeof setInterval> | null = null;

  private readonly user = viewChild.required<ElementRef<HTMLInputElement>>('user');

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stopTimer());
    const saved = readRemembered();
    if (saved) this.form.patchValue({ userName: saved, remember: true });
  }

  /** Bỏ chọn thì xoá ngay tên đã lưu, không chờ lần đăng nhập sau. */
  protected onRememberChange(): void {
    if (!this.form.controls.remember.value) writeRemembered(null);
  }
  private readonly password = viewChild.required<PasswordField>('password');

  async submit(): Promise<void> {
    if (this.submitting()) return;
    const userName = this.form.controls.userName.value.trim();
    const password = this.form.controls.password.value;
    this.userError.set(userName ? null : 'Nhập tên đăng nhập.');
    this.passwordError.set(password ? null : 'Nhập mật khẩu.');
    if (!userName) return this.user().nativeElement.focus();
    if (!password) return this.password().focus();

    if (this.wait() !== null) return;

    this.tried.set(true);
    this.error.set(null);
    this.unlockedNote.set('');
    this.password().hide(); // Gửi đi thì ẩn lại mật khẩu (GOV.UK password input).
    this.submitting.set(true);
    try {
      const me = await this.auth.login(userName, password);
      writeRemembered(this.form.controls.remember.value ? userName : null);
      // Xoá mật khẩu và trạng thái "đang gửi" trước khi rời trang, để Back (bfcache) không thấy lại chúng.
      this.form.controls.password.setValue('');
      this.submitting.set(false);
      this.auth.enter(me, this.returnUrl());
    } catch (err) {
      const p = toProblem(err);
      this.submitting.set(false);
      this.form.controls.password.setValue('');
      if (p.retryAfterSeconds && (p.code === 'locked_out' || p.code === 'rate_limited' || p.status === 429)) {
        this.startLock(p.retryAfterSeconds, p.code === 'locked_out' ? userName : null);
      }
      // Lỗi validate của server gắn vào ô; các lỗi khác không nói rõ ô nào sai.
      this.userError.set(p.errors['userName']?.[0] ?? null);
      this.passwordError.set(p.errors['password']?.[0] ?? null);
      this.error.set(loginError(p));
      this.password().focus();
    }
  }

  private startLock(seconds: number, userName: string | null): void {
    this.now.set(Date.now());
    this.lock.set({ until: Date.now() + Math.ceil(seconds) * 1000, userName });
    this.stopTimer();
    this.timer = setInterval(() => {
      this.now.set(Date.now());
      const l = this.lock();
      if (l && Date.now() >= l.until) {
        this.stopTimer();
        this.lock.set(null);
        this.unlockedNote.set('Đã hết thời gian chờ, có thể đăng nhập lại.');
      }
    }, 1000);
  }

  private stopTimer(): void {
    if (this.timer) clearInterval(this.timer);
    this.timer = null;
  }
}

function readRemembered(): string | null {
  try {
    return localStorage.getItem(REMEMBER_KEY);
  } catch {
    return null; // Trình duyệt chặn bộ nhớ (chế độ riêng tư) thì coi như chưa lưu.
  }
}

function writeRemembered(userName: string | null): void {
  try {
    if (userName) localStorage.setItem(REMEMBER_KEY, userName);
    else localStorage.removeItem(REMEMBER_KEY);
  } catch {
    /* Không lưu được thì thôi, đăng nhập vẫn chạy. */
  }
}
