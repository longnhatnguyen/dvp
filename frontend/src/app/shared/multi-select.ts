import {
  ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild,
} from '@angular/core';
import { Icon } from './icon';
import {
  MsGroup, groupState, parseSelection, sameSelection, selectionLabel, serializeSelection, toggleGroup, toggleOption,
} from './multi-select-rules';

let nextId = 0;

/**
 * Ô chọn nhiều mục theo nhóm. Popover ở top layer (cùng khung `.cal` với ô chọn ngày): mỗi nhóm một dòng cha có ô tích
 * 3 trạng thái, mục con thụt lề, đường kẻ giữa các nhóm. Áp khi đóng (Xong, Esc, bấm ra ngoài), không gọi API theo
 * từng lần tích. Giá trị vào/ra là chuỗi `a,b,c` (rỗng = mọi mục).
 */
@Component({
  selector: 'app-multi-select',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button #trigger type="button" class="input ms__trigger" [id]="inputId()" [attr.popovertarget]="popId"
      [attr.aria-expanded]="open()" [attr.aria-controls]="popId" aria-haspopup="dialog">
      <span class="ms__text" [class.ms__text--all]="current().size === 0">{{ label() }}</span>
      @if (current().size > 1) { <span class="ms__count" aria-hidden="true">{{ current().size }}</span> }
      <app-icon name="chevronDown" [size]="16" class="ms__arrow" />
    </button>

    <div #pop popover="auto" class="cal ms__pop" role="dialog" [id]="popId" [attr.aria-label]="dialogLabel()"
      (beforetoggle)="onBeforeToggle($event)" (toggle)="onToggle($event)">
      <div class="ms__list">
        @for (g of groups(); track g.label; let gi = $index) {
          <fieldset class="ms__group">
            <legend class="sr-only">{{ g.label }}</legend>
            <label class="ms__row ms__row--parent">
              <input type="checkbox" [checked]="state(g) === 'all'" [indeterminate]="state(g) === 'some'"
                [attr.aria-checked]="state(g) === 'some' ? 'mixed' : state(g) === 'all'" (change)="draft.set(toggleGroup(g, draft()))" />
              <span>{{ g.label }}</span>
              @if (state(g) === 'some') { <span class="ms__sub">{{ countIn(g) }}/{{ g.options.length }}</span> }
            </label>
            @for (o of g.options; track o.value) {
              <label class="ms__row ms__row--child">
                <input type="checkbox" [checked]="draft().has(o.value)" (change)="draft.set(toggleOption(o.value, draft()))" />
                <span>{{ o.label }}</span>
              </label>
            }
          </fieldset>
        }
      </div>
      <div class="cal__foot">
        <button type="button" class="cal__link" [disabled]="draft().size === 0" (click)="draft.set(empty)">Bỏ chọn</button>
        <button type="button" class="cal__link cal__link--strong" (click)="pop.hidePopover()">Xong</button>
      </div>
    </div>
  `,
  styles: `
    /*
     * min-width: 0 và nút width: 100%: chọn một mục tên dài (vd. "Tạm khoá do nhập sai") thì chữ cắt "…",
     * không đẩy ô lọc (grid/flex cha) rộng ra làm tràn ngang trên điện thoại.
     */
    :host { display: block; min-width: 0; }
    .ms__trigger {
      display: flex; align-items: center; gap: 8px; width: 100%; min-height: 40px; padding: 0 10px 0 12px;
      text-align: left; cursor: pointer; font-size: 14px;
      &:hover { border-color: var(--text-3); }
      &[aria-expanded='true'] { border-color: var(--brand-accent); }
    }
    @media (pointer: coarse) { .ms__trigger { min-height: 44px; } }
    .ms__text { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .ms__text--all { color: var(--text-2); }
    .ms__count {
      display: inline-grid; place-items: center; min-width: 20px; height: 20px; padding: 0 6px; border-radius: 999px;
      background: color-mix(in srgb, var(--brand-accent) 14%, transparent); color: var(--text-1); font-size: 12px; font-weight: 650;
    }
    .ms__arrow { color: var(--text-3); transition: transform 0.15s; }
    [aria-expanded='true'] .ms__arrow { transform: rotate(180deg); }

    .ms__pop { width: 320px; padding: 6px 6px 10px; }
    .ms__list { max-height: min(420px, 60vh); overflow: auto; overscroll-behavior: contain; }
    .ms__group { margin: 0; padding: 4px 0; border: 0; min-width: 0; }
    .ms__group + .ms__group { margin-top: 4px; padding-top: 8px; border-top: 1px solid var(--border); }
    .ms__row {
      display: flex; align-items: center; gap: 10px; min-height: 34px; padding: 0 8px; border-radius: 8px;
      font-size: 14px; color: var(--text-1); cursor: pointer;
      &:hover { background: var(--surface-2); }
      input { width: 16px; height: 16px; margin: 0; flex: none; accent-color: var(--brand); cursor: pointer; }
    }
    :root[data-theme='dark'] .ms__row input { accent-color: var(--brand-accent); }
    .ms__row--parent { font-weight: 650; }
    .ms__row--child { padding-left: 34px; color: var(--text-2); }
    .ms__row--child:has(input:checked) { color: var(--text-1); }
    .ms__sub { margin-left: auto; font-size: 12px; font-weight: 500; color: var(--text-3); font-variant-numeric: tabular-nums; }
    @media (pointer: coarse) { .ms__row { min-height: 44px; } }
  `,
})
export class MultiSelect {
  readonly inputId = input.required<string>();
  readonly groups = input.required<readonly MsGroup[]>();
  /** Chuỗi `a,b,c`; rỗng là mọi mục. Mục là tiền tố (URL cũ) được bung thành các mục con. */
  readonly value = input('');
  readonly allLabel = input('Tất cả');
  /** Danh từ đếm: "3 hành động". */
  readonly noun = input('mục');
  readonly dialogLabel = input('Chọn mục');
  readonly valueChange = output<string>();

  protected readonly popId = `ms-pop-${++nextId}`;
  protected readonly open = signal(false);
  protected readonly empty = new Set<string>();
  protected readonly current = computed(() => parseSelection(this.value(), this.groups()));
  /** Lựa chọn đang sửa trong popover; áp khi đóng. */
  protected readonly draft = signal<Set<string>>(new Set());
  protected readonly label = computed(() => selectionLabel(this.current(), this.groups(), this.allLabel(), this.noun()));

  protected readonly toggleGroup = toggleGroup;
  protected readonly toggleOption = toggleOption;

  private readonly injector = inject(Injector);
  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');
  private readonly pop = viewChild.required<ElementRef<HTMLElement>>('pop');

  protected state(g: MsGroup) {
    return groupState(g, this.draft());
  }

  protected countIn(g: MsGroup): number {
    return g.options.filter(o => this.draft().has(o.value)).length;
  }

  protected onBeforeToggle(e: Event): void {
    if ((e as ToggleEvent).newState === 'open') this.draft.set(new Set(this.current()));
  }

  protected onToggle(e: Event): void {
    const opened = (e as ToggleEvent).newState === 'open';
    this.open.set(opened);
    if (opened) {
      this.place();
      afterNextRender(() => this.pop().nativeElement.querySelector<HTMLInputElement>('input')?.focus(), { injector: this.injector });
      addEventListener('scroll', this.reposition, { capture: true, passive: true });
      addEventListener('resize', this.reposition, { passive: true });
      return;
    }
    removeEventListener('scroll', this.reposition, { capture: true });
    removeEventListener('resize', this.reposition);
    if (document.activeElement === document.body) this.trigger().nativeElement.focus();
    // Áp khi đóng: chỉ báo ra ngoài khi lựa chọn thật sự đổi.
    if (!sameSelection(this.draft(), this.current())) this.valueChange.emit(serializeSelection(this.draft(), this.groups()));
  }

  private readonly reposition = () => { if (this.open()) this.place(); };

  /** Dưới ô, canh trái; thiếu chỗ phía dưới thì lật lên trên, không tràn mép phải. */
  private place(): void {
    const a = this.trigger().nativeElement.getBoundingClientRect();
    const pop = this.pop().nativeElement;
    pop.style.width = `${Math.max(320, a.width)}px`;
    const h = pop.offsetHeight, w = pop.offsetWidth, gap = 6;
    const below = a.bottom + gap + h <= innerHeight || a.top - gap - h < 0;
    pop.style.top = `${Math.max(8, below ? a.bottom + gap : a.top - gap - h)}px`;
    pop.style.left = `${Math.max(8, Math.min(a.left, innerWidth - w - 8))}px`;
  }
}
