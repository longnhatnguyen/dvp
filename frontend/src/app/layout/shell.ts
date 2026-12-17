import { ChangeDetectionStrategy, Component, DOCUMENT, DestroyRef, ElementRef, afterNextRender, computed, inject, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthService } from '../core/auth';
import { AdminArea, pathOf, visibleAdminPages, visibleSyncPages, visibleTabs } from '../core/auth-rules';
import { TABS, TabInfo } from '../core/tabs';
import { Icon, IconName } from '../shared/icon';
import { SyncButton } from '../features/sync/sync-button';
import { FilterBar } from './filter-bar';
import { MenuLink, ShellMenu } from './shell-menu';

export const ADMIN_ICONS: Record<AdminArea, IconName> = { users: 'user', roles: 'shield', audit: 'history' };
/** Theo thứ tự SYNC_PAGES: Đồng bộ, Kỳ ghi nhận. */
const SYNC_ICONS: IconName[] = ['refresh', 'anchor'];

/** Khung sau đăng nhập: điều hướng theo quyền, thanh trên cùng, menu người dùng. Route cha của mọi màn trong app. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, FilterBar, Icon, ShellMenu, SyncButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  private readonly url = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map(e => e.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  /** Menu chỉ có mục được phép, không có mục xám (báo cáo UX mục 4). */
  protected readonly tabs = computed<TabInfo[]>(() => visibleTabs(this.auth.me()).map(id => TABS.find(t => t.id === id)!));
  /** Khu quản trị: 3 trang quản trị theo `me.admin`, rồi 2 trang đồng bộ theo `me.canSyncData` (contract v1.4). */
  protected readonly adminPages = computed<MenuLink[]>(() => {
    const me = this.auth.me();
    return [
      ...visibleAdminPages(me).map(p => ({ key: p.area, path: p.path, navLabel: p.navLabel, icon: ADMIN_ICONS[p.area] })),
      ...visibleSyncPages(me).map((p, i) => ({ key: p.path, path: p.path, navLabel: p.navLabel, icon: SYNC_ICONS[i] })),
    ];
  });
  protected readonly canSync = computed(() => !!this.auth.me()?.canSyncData);
  /** Thanh đáy trên điện thoại: màn số liệu; tài khoản chỉ có quản trị thì là các trang quản trị. */
  protected readonly mobileCount = computed(() => this.tabs().length || this.adminPages().length);

  /** Màn số liệu đang mở; bộ lọc kỳ và "Số liệu đến" chỉ có ở 5 màn này. */
  protected readonly dataTab = computed(() => {
    const path = pathOf(this.url()).replace(/^\/+/, '');
    return TABS.find(t => t.path === path) ?? null;
  });

  private readonly topbar = viewChild.required<ElementRef<HTMLElement>>('topbar');

  constructor() {
    // P1-13: scroll-padding bằng chiều cao phần dính, để Tab/Shift+Tab không đưa focus xuống dưới thanh dính.
    const root = inject(DOCUMENT).documentElement;
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      const bar = this.topbar().nativeElement;
      const nav = bar.ownerDocument.querySelector<HTMLElement>('.sidebar');
      const sync = () => {
        root.style.setProperty('--sticky-top', `${bar.offsetHeight}px`);
        const fixedNav = nav && getComputedStyle(nav).position === 'fixed';
        root.style.setProperty('--sticky-bottom', fixedNav ? `${nav.offsetHeight}px` : '0px');
      };
      const observer = new ResizeObserver(sync);
      observer.observe(bar);
      if (nav) observer.observe(nav);
      sync();
      destroyRef.onDestroy(() => {
        observer.disconnect();
        root.style.removeProperty('--sticky-top');
        root.style.removeProperty('--sticky-bottom');
      });
    });
  }

  /** Chip phạm vi: tính từ me, không chờ số liệu của trang (brief 3a). */
  protected readonly scope = computed(() => {
    const me = this.auth.me();
    const tab = this.dataTab()?.id;
    if (me?.workforceScope !== 'own' || !me.department || (tab !== 'overview' && tab !== 'workforce')) return null;
    return me.department;
  });
}
