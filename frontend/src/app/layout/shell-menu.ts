import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../core/auth';
import { ThemeService } from '../core/theme';
import { Message, requestError, toProblem } from '../core/auth-rules';
import { Icon, IconName } from '../shared/icon';
import { MyLoginHistory } from '../features/auth/my-login-history';

export interface MenuLink {
  key: string;
  path: string;
  navLabel: string;
  icon: IconName;
}

/**
 * Menu người dùng kiểu disclosure: nút mở/đóng có aria-expanded, đi bằng Tab,
 * Esc đóng và trả focus về nút, bấm ra ngoài hoặc Tab ra ngoài thì đóng.
 */
@Component({
  selector: 'app-shell-menu',
  imports: [RouterLink, Icon, MyLoginHistory],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(keydown.escape)': 'close(true)',
    '(focusout)': 'onFocusOut($event)',
    // pointerdown thay cho click: Safari trên iOS không phát click khi chạm vào vùng không bấm được.
    '(document:pointerdown)': 'onDocumentPointer($event)',
  },
  template: `
    <button #trigger type="button" class="trigger" [attr.aria-controls]="open() ? 'user-menu' : null" [attr.aria-expanded]="open()" (click)="toggle()">
      <span class="avatar" aria-hidden="true">{{ initials() }}</span>
      <app-icon name="chevron" [size]="14" class="trigger__chev" />
      <span class="sr-only">Tài khoản {{ me()?.fullName }}</span>
    </button>
    @if (open()) {
      <div class="panel" id="user-menu">
        <div class="who">
          <b>{{ me()?.fullName }}</b>
          <span>{{ me()?.userName }} · {{ me()?.department?.name ?? 'Không thuộc phòng ban' }}</span>
          @if (me()?.roles?.length) { <span>Vai trò: {{ me()?.roles?.join(', ') }}</span> }
        </div>
        <a class="item" routerLink="/doi-mat-khau" [queryParams]="{ returnUrl: router.url }" (click)="close()">
          <app-icon name="key" [size]="18" />Đổi mật khẩu
        </a>
        <button type="button" class="item" (click)="openHistory()">
          <app-icon name="history" [size]="18" />Lịch sử đăng nhập của tôi
        </button>
        <button type="button" class="item" (click)="theme.toggle()">
          <app-icon [name]="theme.mode() === 'dark' ? 'sun' : 'moon'" [size]="18" />
          {{ theme.mode() === 'dark' ? 'Giao diện sáng' : 'Giao diện tối' }}
        </button>
        @for (l of adminLinks(); track l.key) {
          <a class="item item--mobile" [routerLink]="'/' + l.path" (click)="close()"><app-icon [name]="l.icon" [size]="18" />{{ l.navLabel }}</a>
        }
        <button type="button" class="item" [disabled]="leaving()" (click)="logout()">
          <app-icon name="logout" [size]="18" />{{ leaving() ? 'Đang đăng xuất…' : 'Đăng xuất' }}
        </button>
        <div role="alert">
          @if (error(); as e) { <p class="error">{{ e.title }} {{ e.hint }}</p> }
        </div>
      </div>
    }
    @if (history()) { <app-my-login-history (closed)="closeHistory()" /> }
  `,
  styles: `
    :host { position: relative; display: block; }
    .trigger {
      display: flex; align-items: center; gap: 4px; min-height: 40px; padding: 2px 6px 2px 2px;
      border: 1px solid transparent; border-radius: 999px; background: transparent; color: var(--text-1); cursor: pointer;
      &:hover, &[aria-expanded='true'] { background: var(--surface-2); border-color: var(--border); }
    }
    .avatar {
      display: grid; place-items: center; width: 34px; height: 34px; border-radius: 50%;
      background: var(--brand); color: #fff; font-size: 13px; font-weight: 650; letter-spacing: 0.02em;
    }
    .trigger__chev { transform: rotate(90deg); color: var(--text-3); }
    .panel {
      position: absolute; right: 0; top: calc(100% + 6px); z-index: 30; width: min(300px, calc(100vw - 24px));
      padding: 6px; border: 1px solid var(--border); border-radius: var(--radius); background: var(--surface);
      box-shadow: var(--shadow-hover);
      /* Không bao giờ dài quá màn: màn thấp (xoay ngang) thì cuộn trong menu. */
      max-height: calc(100dvh - 72px); overflow-y: auto; overscroll-behavior: contain;
    }
    .who { display: grid; gap: 2px; padding: 10px 10px 12px; margin-bottom: 4px; border-bottom: 1px solid var(--border); font-size: 13px; color: var(--text-2); }
    .who b { font-size: 14px; color: var(--text-1); }
    .item {
      display: flex; align-items: center; gap: 10px; width: 100%; min-height: 44px; padding: 0 10px; border: 0; border-radius: 8px;
      background: none; color: var(--text-1); font: inherit; font-size: 14px; text-decoration: none; text-align: left; cursor: pointer;
      &:hover:not(:disabled) { background: var(--surface-2); }
      &:disabled { opacity: 0.6; cursor: wait; }
    }
    .item--mobile { display: none; }
    .error { margin: 6px 10px; font-size: 13px; color: var(--critical-text); }
    @media (pointer: coarse) { .trigger { min-height: 44px; } .avatar { width: 40px; height: 40px; } }
    @media (max-width: 900px) { .item--mobile { display: flex; } }
    @media (max-width: 600px) { .trigger { padding-right: 2px; } .trigger__chev { display: none; } }
    /* Xoay ngang (thấp): mục gọn hơn để thấy hết menu. */
    @media (max-height: 500px) { .who { padding: 6px 10px 8px; } .item { min-height: 38px; } }
  `,
})
export class ShellMenu {
  /** Trang quản trị không có trên thanh đáy (tài khoản vừa có màn số liệu vừa có quyền quản trị): hiện trong menu trên điện thoại. */
  readonly adminLinks = input<MenuLink[]>([]);

  private readonly auth = inject(AuthService);
  protected readonly router = inject(Router);
  protected readonly theme = inject(ThemeService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');

  protected readonly me = this.auth.me;
  protected readonly open = signal(false);
  protected readonly leaving = signal(false);
  protected readonly error = signal<Message | null>(null);
  /** Hộp thoại "Lịch sử đăng nhập của tôi" (contract v1.16 mục 18.6), nằm ngoài panel để panel đóng được. */
  protected readonly history = signal(false);

  protected readonly initials = computed(() => {
    const words = (this.me()?.fullName ?? '').trim().split(/\s+/).filter(Boolean);
    if (!words.length) return '?';
    const first = words.length > 1 ? words[0][0] : ''; // Họ và tên: "Nguyễn Văn An" thành "NA".
    return (first + words[words.length - 1][0]).toUpperCase();
  });

  protected toggle(): void {
    this.open.update(v => !v);
    this.error.set(null);
  }

  close(returnFocus = false): void {
    if (!this.open()) return;
    this.open.set(false);
    if (returnFocus) this.trigger().nativeElement.focus();
  }

  protected openHistory(): void {
    this.close();
    this.history.set(true);
  }

  /** Nút đã mở hộp thoại nằm trong panel đã đóng: trả focus về nút tài khoản. */
  protected closeHistory(): void {
    this.history.set(false);
    this.trigger().nativeElement.focus();
  }

  protected onFocusOut(event: FocusEvent): void {
    const next = event.relatedTarget as Node | null;
    if (next && !this.host.nativeElement.contains(next)) this.close();
  }

  protected onDocumentPointer(event: PointerEvent): void {
    if (!this.host.nativeElement.contains(event.target as Node)) this.close();
  }

  protected async logout(): Promise<void> {
    this.leaving.set(true);
    this.error.set(null);
    try {
      await this.auth.logout();
    } catch (err) {
      this.leaving.set(false);
      this.error.set(requestError(toProblem(err), 'Chưa đăng xuất được.'));
    }
  }
}
