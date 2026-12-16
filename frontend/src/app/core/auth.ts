import { HttpClient } from '@angular/common/http';
import { DOCUMENT, Injectable, inject, signal } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { filter, firstValueFrom } from 'rxjs';
import {
  AdminArea,
  CHANGE_PASSWORD_PATH,
  FORBIDDEN_PATH,
  LOGIN_PATH,
  Me,
  canOpen,
  homePath,
  pathOf,
  requirementLabel,
  requirementOf,
  safeReturnUrl,
  toProblem,
} from './auth-rules';
import { TabId } from './models';
import { TABS } from './tabs';

export interface Notice {
  text: string;
  tone: 'info' | 'success' | 'warning';
  /** Thông báo sống tới khi người dùng rời đường dẫn này. */
  path: string;
}

/**
 * Phiên đăng nhập phía FE. `me` được nạp trước khi app khởi động (provideAppInitializer),
 * nên guard đọc được ngay mà không phải chờ.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);

  private readonly current = signal<Me | null>(null);
  /** Tài khoản đang đăng nhập; null khi chưa đăng nhập. */
  readonly me = this.current.asReadonly();

  private readonly noticeState = signal<Notice | null>(null);
  readonly notice = this.noticeState.asReadonly();

  /** Trong phiên trang này đã tải được `me` (contract mục 10: thêm `reason=expired` khi gặp 401). */
  private hadSession = false;
  private inflight: Promise<Me | null> | null = null;
  private redirecting = false;

  constructor() {
    this.router.events.pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd)).subscribe(e => {
      const n = this.noticeState();
      if (n && pathOf(e.urlAfterRedirects) !== n.path) this.noticeState.set(null);
    });
  }

  /** Nạp lại `me`. Gộp các lần gọi trùng nhau. 401 thì coi như chưa đăng nhập; lỗi mạng thì giữ nguyên. */
  load(): Promise<Me | null> {
    this.inflight ??= firstValueFrom(this.http.get<Me>('/api/auth/me'))
      .then(me => {
        this.current.set(me);
        this.hadSession = true;
        return me;
      })
      .catch((err: unknown) => {
        if (toProblem(err).status === 401) this.current.set(null);
        return this.current();
      })
      .finally(() => (this.inflight = null));
    return this.inflight;
  }

  login(userName: string, password: string): Promise<Me> {
    return firstValueFrom(this.http.post<Me>('/api/auth/login', { userName, password }));
  }

  /** Sau khi đăng nhập: điều hướng cứng để không còn state của phiên trước (contract mục 10). */
  enter(me: Me, returnUrl: unknown): void {
    const back = safeReturnUrl(returnUrl);
    if (me.mustChangePassword) {
      this.document.location.assign(CHANGE_PASSWORD_PATH + (back ? `?returnUrl=${encodeURIComponent(back)}` : ''));
      return;
    }
    this.document.location.assign(this.afterAuth(me, back));
  }

  /** Đích sau đăng nhập hoặc đổi mật khẩu: `returnUrl` nếu tài khoản mở được, không thì trang đầu. */
  afterAuth(me: Me, back: string | null): string {
    if (!back) return homePath(me);
    const path = pathOf(back);
    return path !== FORBIDDEN_PATH && path !== CHANGE_PASSWORD_PATH && canOpen(me, back) ? back : homePath(me);
  }

  async logout(): Promise<void> {
    for (let attempt = 0; ; attempt++) {
      try {
        await firstValueFrom(this.http.post('/api/auth/logout', null));
        break;
      } catch (err) {
        const p = toProblem(err);
        if (p.status === 401) break; // Phiên đã hết, coi như đã đăng xuất.
        if (p.code === 'xsrf_invalid' && attempt === 0) {
          await this.load(); // GET me đặt lại cookie XSRF-TOKEN, rồi thử một lần nữa.
          continue;
        }
        throw err;
      }
    }
    this.document.location.assign(LOGIN_PATH);
  }

  async changePassword(currentPassword: string, newPassword: string): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/change-password', { currentPassword, newPassword }));
    this.current.update(m => m && { ...m, mustChangePassword: false });
    await this.load();
  }

  canView(tab: TabId): boolean {
    return this.current()?.tabs.includes(tab) ?? false;
  }

  canAdmin(area: AdminArea): boolean {
    return this.current()?.admin.includes(area) ?? false;
  }

  homePath(): string {
    return homePath(this.current());
  }

  flash(text: string, tone: Notice['tone'] = 'info', path = pathOf(this.router.url)): void {
    this.noticeState.set({ text, tone, path });
  }

  dismissNotice(): void {
    this.noticeState.set(null);
  }

  // ----- Gọi từ interceptor (contract mục 10) -----

  /** 401 ngoài login/me: sang trang đăng nhập, kèm `returnUrl` và `reason=expired` nếu phiên trang này đã có `me`. */
  sessionExpired(): void {
    if (this.redirecting) return;
    this.redirecting = true;
    const returnUrl = safeReturnUrl(this.router.url);
    const reason = this.hadSession ? 'expired' : null;
    this.current.set(null);
    void this.router
      .navigate([LOGIN_PATH], { queryParams: { returnUrl, reason } })
      .finally(() => (this.redirecting = false));
  }

  /** 403 `must_change_password`: sang trang đổi mật khẩu. */
  async mustChange(): Promise<void> {
    await this.load();
    this.current.update(m => m && { ...m, mustChangePassword: true });
    const back = safeReturnUrl(this.router.url);
    void this.router.navigate([CHANGE_PASSWORD_PATH], {
      queryParams: { returnUrl: back && pathOf(back) !== CHANGE_PASSWORD_PATH ? back : null },
    });
  }

  /**
   * 403 khác: nạp lại `me` để menu đúng quyền. Nếu màn đang xem không còn được phép thì chuyển sang
   * trang đầu (kèm thông báo lý do), hoặc `/khong-co-quyen` khi không còn màn nào.
   */
  async forbidden(): Promise<void> {
    const before = this.router.url;
    const me = await this.load();
    if (!me || this.router.url !== before || canOpen(me, before)) return;
    const home = homePath(me);
    if (home === FORBIDDEN_PATH) {
      void this.router.navigate([FORBIDDEN_PATH], { queryParams: { trang: trangParam(before) } });
      return;
    }
    const label = requirementLabel(requirementOf(before));
    this.flash(
      label ? `Tài khoản của bạn không còn quyền xem ${label}. Đã chuyển về màn bạn được xem.` : 'Tài khoản của bạn không còn quyền xem màn vừa mở.',
      'warning',
      home,
    );
    const toDataTab = TABS.some(t => '/' + t.path === home);
    void this.router.navigate([home], { queryParamsHandling: toDataTab ? 'preserve' : undefined });
  }
}

/** Giá trị `?trang=` của `/khong-co-quyen`: đường dẫn bị chặn, bỏ dấu `/` đầu. */
export function trangParam(url: string): string {
  return pathOf(url).replace(/^\/+/, '');
}
