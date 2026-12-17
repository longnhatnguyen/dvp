import { ChangeDetectionStrategy, Component, computed, inject, input, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth';
import { Message, passwordChecks, requestError, safeReturnUrl, toProblem } from '../../core/auth-rules';
import { Icon } from '../../shared/icon';
import { PasswordField } from './password-field';
import { ThemeToggle } from '../../shared/theme-toggle';

/**
 * Đổi mật khẩu (báo cáo UX mục 3.4): hai ô, không có ô nhập lại; quy tắc hiện sẵn và cập nhật khi gõ.
 * Khi bị bắt đổi thì không có nút Huỷ, nhưng có nút Đăng xuất (contract mục 10).
 */
@Component({
  selector: 'app-change-password-page',
  imports: [ReactiveFormsModule, RouterLink, Icon, PasswordField, ThemeToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="auth-page">
      <app-theme-toggle />
      <section class="auth-card" aria-labelledby="cp-title">
        <div class="auth-brand">
          <img src="logo.png" alt="" width="44" height="44" />
          <div><b>Cảng Đình Vũ</b><span>DVP ONE</span></div>
        </div>
        @if (forced()) {
          <h1 id="cp-title">Đặt mật khẩu mới</h1>
          <p class="auth-lead">Tài khoản <b>{{ me()?.userName }}</b> đang dùng mật khẩu tạm. Đặt mật khẩu mới để tiếp tục.</p>
        } @else {
          <h1 id="cp-title">Đổi mật khẩu</h1>
          <p class="auth-lead">Tài khoản <b>{{ me()?.userName }}</b>.</p>
        }

        <div role="alert">
          @if (error(); as e) {
            <div class="form-alert form-alert--critical">
              <app-icon name="critical" [size]="18" />
              <div><b>{{ e.title }}</b>@if (e.hint) { <p>{{ e.hint }}</p> }</div>
            </div>
          }
        </div>

        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <app-password-field #current [control]="form.controls.current" inputId="cp-current"
            [label]="forced() ? 'Mật khẩu hiện tại (mật khẩu tạm)' : 'Mật khẩu hiện tại'" autocomplete="current-password"
            [error]="currentError()" />

          <app-password-field #next [control]="form.controls.next" inputId="cp-new" label="Mật khẩu mới"
            autocomplete="new-password" describedByExtra="cp-rules" [error]="nextError()" />
          <ul class="rules" id="cp-rules" aria-label="Yêu cầu của mật khẩu mới">
            @for (c of checks(); track c.id) {
              <li [class.ok]="c.ok">
                <app-icon [name]="c.ok ? 'check' : 'circle'" [size]="16" />{{ c.label }}<span class="sr-only">{{ c.ok ? ': đạt' : ': chưa đạt' }}</span>
              </li>
            }
          </ul>

          <button type="submit" class="btn btn--primary btn--block" [disabled]="submitting()">
            {{ submitting() ? 'Đang lưu…' : 'Lưu mật khẩu mới' }}
          </button>
        </form>

        <p class="auth-foot auth-foot--action">
          @if (forced()) {
            <button type="button" class="btn btn--block" (click)="logout()">Đăng xuất</button>
          } @else {
            <a class="btn btn--block" [routerLink]="backTree()">Huỷ, quay lại</a>
          }
        </p>
      </section>
    </main>
  `,
  styles: `
    .rules { display: grid; gap: 4px; margin: -8px 0 22px; padding: 0; list-style: none; font-size: 14px; color: var(--text-2); }
    .rules li { display: flex; align-items: center; gap: 8px; }
    .rules li.ok { color: var(--good-text); }
  `,
})
export class ChangePasswordPage {
  /** Query `?returnUrl=`: đi tiếp tới đây sau khi đổi xong, nếu tài khoản mở được. */
  readonly returnUrl = input<string>();

  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly me = this.auth.me;
  protected readonly forced = computed(() => this.me()?.mustChangePassword ?? false);

  protected readonly form = new FormGroup({
    current: new FormControl('', { nonNullable: true }),
    next: new FormControl('', { nonNullable: true }),
  });
  private readonly values = toSignal(this.form.valueChanges, { initialValue: this.form.getRawValue() });
  protected readonly checks = computed(() => passwordChecks(this.values().current ?? '', this.values().next ?? ''));

  protected readonly submitting = signal(false);
  protected readonly error = signal<Message | null>(null);
  protected readonly currentError = signal<string | null>(null);
  protected readonly nextError = signal<string | null>(null);

  private readonly current = viewChild.required<PasswordField>('current');
  private readonly next = viewChild.required<PasswordField>('next');

  /** Đích khi Huỷ hoặc sau khi đổi xong. */
  protected readonly back = computed(() => {
    const me = this.me();
    return me ? this.auth.afterAuth(me, safeReturnUrl(this.returnUrl())) : '/';
  });

  protected readonly backTree = computed(() => this.router.parseUrl(this.back()));

  async submit(): Promise<void> {
    if (this.submitting()) return;
    const { current, next } = this.form.getRawValue();
    const failed = this.checks().filter(c => !c.ok);
    this.currentError.set(current ? null : 'Nhập mật khẩu hiện tại.');
    this.nextError.set(failed.length ? `Mật khẩu mới chưa đạt: ${failed.map(c => c.label.toLowerCase()).join(', ')}.` : null);
    if (!current) return this.current().focus();
    if (failed.length) return this.next().focus();

    this.error.set(null);
    this.current().hide();
    this.next().hide();
    this.submitting.set(true);
    try {
      await this.auth.changePassword(current, next);
      this.auth.flash('Đã đổi mật khẩu.', 'success', this.back().split(/[?#]/, 1)[0]);
      await this.router.navigateByUrl(this.back());
    } catch (err) {
      const p = toProblem(err);
      this.submitting.set(false);
      this.currentError.set(p.errors['currentPassword']?.[0] ?? null);
      this.nextError.set(p.errors['newPassword']?.[0] ?? null);
      if (this.currentError()) return this.current().focus();
      if (this.nextError()) return this.next().focus();
      // 401 và 403 do interceptor điều hướng; ở đây chỉ báo lỗi còn lại.
      if (p.status !== 401 && p.status !== 403) this.error.set(requestError(p, 'Chưa đổi được mật khẩu.'));
    }
  }

  protected async logout(): Promise<void> {
    try {
      await this.auth.logout();
    } catch (err) {
      this.error.set(requestError(toProblem(err), 'Chưa đăng xuất được.'));
    }
  }
}
