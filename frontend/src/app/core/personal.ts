import { HttpClient, httpResource } from '@angular/common/http';
import { Injectable, computed, inject, linkedSignal, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthService } from './auth';
import { requestError, toProblem } from './auth-rules';
import { FAVORITE_LIMIT, SavedFilter, SavedFilterRequest, moveFavorite, sortFilters, toggleFavorite, writableFavorites } from './personal-rules';

const FILTERS = '/api/me/filters';
const FAVORITES = '/api/me/favorites';

/**
 * Dữ liệu cá nhân của tài khoản đang đăng nhập (contract v1.15 mục 17): bộ lọc đã lưu và báo cáo yêu thích.
 * Request gắn với tên đăng nhập: đổi tài khoản (đăng xuất, đăng nhập người khác) thì tải lại, không giữ dữ liệu người trước.
 * URL tương đối để HttpClient tự gắn X-XSRF-TOKEN.
 */
@Injectable({ providedIn: 'root' })
export class PersonalData {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly user = computed(() => this.auth.me()?.userName ?? null);

  // ----- Bộ lọc đã lưu -----

  /** Chỉ tải khi người dùng mở danh sách lần đầu. */
  private readonly filtersWanted = signal(false);
  readonly filters = httpResource<SavedFilter[]>(() => (this.user() && this.filtersWanted() ? FILTERS : undefined));
  readonly filterList = computed(() => (this.filters.hasValue() ? sortFilters(this.filters.value()) : []));

  loadFilters(): void {
    if (!this.filtersWanted()) this.filtersWanted.set(true);
    else if (this.filters.error()) this.filters.reload();
  }

  async createFilter(body: SavedFilterRequest): Promise<SavedFilter> {
    const saved = await firstValueFrom(this.http.post<SavedFilter>(FILTERS, body));
    this.filters.update(list => [...(list ?? []), saved]);
    return saved;
  }

  async updateFilter(id: number, body: SavedFilterRequest): Promise<SavedFilter> {
    const saved = await firstValueFrom(this.http.put<SavedFilter>(`${FILTERS}/${id}`, body));
    this.filters.update(list => (list ?? []).map(f => (f.id === id ? saved : f)));
    return saved;
  }

  async deleteFilter(id: number): Promise<void> {
    await firstValueFrom(this.http.delete<void>(`${FILTERS}/${id}`));
    this.filters.update(list => (list ?? []).filter(f => f.id !== id));
  }

  // ----- Yêu thích -----

  readonly favorites = httpResource<{ reportIds: string[] }>(() => (this.user() ? FAVORITES : undefined));
  /** Danh sách đang hiện: cập nhật ngay khi bấm (lạc quan), ghi lên máy chủ theo thứ tự bấm. */
  readonly favoriteIds = linkedSignal<string[]>(() => (this.favorites.hasValue() ? this.favorites.value().reportIds : []));
  readonly favoriteSet = computed(() => new Set(this.favoriteIds()));

  /**
   * Trạng thái để ghi (C1): chỉ ghi khi danh sách đã đồng bộ với máy chủ. Đang tải thì khoá nút sao; tải lỗi thì bấm sao
   * là thử tải lại, không ghi gì.
   */
  readonly favoriteStatus = computed<'loading' | 'error' | 'ready'>(() => {
    if (this.favorites.error()) return 'error';
    return this.writable() ? 'ready' : 'loading';
  });
  private readonly writable = computed(() =>
    writableFavorites({ loaded: this.favorites.hasValue(), loading: this.favorites.isLoading(), ids: this.favoriteIds() }),
  );

  private writes = Promise.resolve();
  private seq = 0;

  toggleFavorite(id: string): void {
    if (this.retryIfFailed()) return;
    const base = this.writable();
    if (!base) return;
    const next = toggleFavorite(base, id);
    if (!next) {
      this.reportFavoriteError(`Đã có ${FAVORITE_LIMIT} báo cáo yêu thích. Bỏ bớt rồi thêm lại.`);
      return;
    }
    this.saveFavorites(next);
  }

  /** Đổi chỗ trên màn Yêu thích (`visible`: id đang hiện). */
  moveFavorite(id: string, visible: readonly string[], delta: -1 | 1): boolean {
    const base = this.writable();
    const next = base ? moveFavorite(base, visible, id, delta) : null;
    if (next) this.saveFavorites(next);
    return !!next;
  }

  private retryIfFailed(): boolean {
    if (!this.favorites.error()) return false;
    this.favorites.reload();
    return true;
  }

  private saveFavorites(next: string[]): void {
    this.favoriteIds.set(next);
    const my = ++this.seq;
    // Ghi lần lượt: lần ghi sau luôn tới máy chủ sau lần trước, danh sách cuối là danh sách người dùng thấy.
    this.writes = this.writes.then(async () => {
      try {
        const res = await firstValueFrom(this.http.put<{ reportIds: string[] }>(FAVORITES, { reportIds: next }));
        if (my === this.seq) this.favoriteIds.set(res.reportIds);
      } catch (err) {
        if (my !== this.seq) return;
        const m = requestError(toProblem(err), 'Chưa lưu được danh sách yêu thích.');
        this.reportFavoriteError([m.title, m.hint].filter(Boolean).join(' '));
        this.favorites.reload();
      }
    });
  }

  /** Báo ở vùng thông báo đầu trang (role=status), không chỉ bằng màu của ngôi sao. */
  private reportFavoriteError(text: string): void {
    this.auth.flash(text, 'warning');
  }
}
