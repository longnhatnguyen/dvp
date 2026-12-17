import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from './icon';
import { PAGE_SIZES, pageCount, pageItems, rangeText } from './pager-rules';

let nextId = 0;

/**
 * Thanh phân trang dùng chung (contract v1.6 mục 14): "1–32 trên 32", chọn số dòng/trang, « ‹ 1 … 5 6 7 … 20 › ».
 * Không giữ trạng thái: trang cha đặt page/pageSize lên URL và truyền vào.
 */
@Component({
  selector: 'app-pager',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nav class="pager" [attr.aria-label]="label()">
      <span class="pager__range" aria-live="polite">{{ range() }}</span>
      <label class="pager__size">
        <span>Số dòng</span>
        <span class="select select--compact">
          <select [id]="sizeId" [value]="pageSize()" (change)="pageSizeChange.emit(+$any($event.target).value)">
            @for (s of sizes; track s) { <option [value]="s" [selected]="s === pageSize()">{{ s }}</option> }
          </select>
        </span>
      </label>
      <div class="pager__pages">
        <button type="button" class="pg pg--end" [disabled]="page() <= 1" (click)="go(1)" aria-label="Trang đầu"><app-icon name="chevronsLeft" [size]="16" /></button>
        <button type="button" class="pg" [disabled]="page() <= 1" (click)="go(prev())" aria-label="Trang trước"><app-icon name="chevronLeft" [size]="16" /></button>
        @for (it of items(); track $index) {
          @if (it === 'gap') {
            <span class="pg pg--gap" aria-hidden="true">…</span>
          } @else {
            <button type="button" class="pg" [class.is-current]="it === page()" [attr.aria-current]="it === page() ? 'page' : null"
              [attr.aria-label]="'Trang ' + it" (click)="go(it)">{{ it }}</button>
          }
        }
        <button type="button" class="pg" [disabled]="page() >= pages()" (click)="go(page() + 1)" aria-label="Trang sau"><app-icon name="chevronRight" [size]="16" /></button>
        <button type="button" class="pg pg--end" [disabled]="page() >= pages()" (click)="go(pages())" aria-label="Trang cuối"><app-icon name="chevronsRight" [size]="16" /></button>
      </div>
    </nav>
  `,
  styles: `
    :host { display: block; }
    .pager { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; margin-top: 12px; font-size: 13px; color: var(--text-2); }
    .pager__range { font-variant-numeric: tabular-nums; margin-right: auto; }
    .pager__size { display: inline-flex; align-items: center; gap: 8px; }
    .pager__size .select select { min-height: 32px; font-size: 13px; }
    .pager__pages { display: inline-flex; align-items: center; gap: 2px; }
    .pg {
      display: inline-grid; place-items: center; min-width: 32px; height: 32px; padding: 0 6px;
      border: 1px solid transparent; border-radius: 8px; background: transparent; color: var(--text-2);
      font: inherit; font-size: 13px; font-variant-numeric: tabular-nums; cursor: pointer;
      &:hover:not(:disabled):not(.is-current) { background: var(--surface-2); color: var(--text-1); }
      &:disabled { opacity: 0.35; cursor: not-allowed; }
      &.is-current { border-color: var(--border-strong); background: var(--surface); color: var(--text-1); font-weight: 650; cursor: default; }
    }
    .pg--gap { cursor: default; color: var(--text-3); }
    @media (pointer: coarse) { .pg { min-width: 44px; height: 44px; } .pager__size .select select { min-height: 44px; } }
    /* Điện thoại: số dòng và khoảng cùng hàng, nút trang hàng riêng; bỏ nút đầu/cuối (đã có số trang 1 và trang cuối). */
    @media (max-width: 600px) {
      .pager__pages { flex: 1 1 100%; flex-wrap: wrap; justify-content: center; }
      .pg { min-width: 40px; }
      .pg--end { display: none; }
    }
  `,
})
export class Pager {
  readonly total = input.required<number>();
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly label = input('Phân trang');
  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly sizes = PAGE_SIZES;
  protected readonly sizeId = `pager-size-${++nextId}`;
  protected readonly pages = computed(() => pageCount(this.total(), this.pageSize()));
  protected readonly items = computed(() => pageItems(this.page(), this.pages()));
  protected readonly range = computed(() => rangeText(this.page(), this.pageSize(), this.total()));

  /** Trang trước; đang ở trang vượt quá số trang (vd vừa đổi bộ lọc) thì về trang cuối. */
  protected prev(): number {
    return Math.min(this.page() - 1, this.pages());
  }

  protected go(p: number): void {
    if (p !== this.page() && p >= 1 && p <= this.pages()) this.pageChange.emit(p);
  }
}
