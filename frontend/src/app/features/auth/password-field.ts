import { ChangeDetectionStrategy, Component, ElementRef, computed, input, signal, viewChild } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Icon } from '../../shared/icon';

/**
 * Ô mật khẩu theo GOV.UK "Password input": nút Hiện/Ẩn có `aria-controls`, báo Caps Lock, lỗi gắn đúng vào ô.
 */
@Component({
  selector: 'app-password-field',
  imports: [ReactiveFormsModule, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'field' },
  template: `
    <label class="field__label" [for]="inputId()">{{ label() }}</label>
    @if (hint()) { <p class="field__hint" [id]="inputId() + '-hint'">{{ hint() }}</p> }
    <div class="input-wrap">
      <input #input class="input" [id]="inputId()" [type]="visible() ? 'text' : 'password'" [formControl]="control()"
        [attr.name]="autocomplete()" [attr.autocomplete]="autocomplete()" autocapitalize="none" spellcheck="false"
        [attr.aria-invalid]="error() ? 'true' : null" [attr.aria-describedby]="describedBy()"
        (keydown)="checkCaps($event)" (keyup)="checkCaps($event)" (blur)="capsLock.set(false)" />
      <button type="button" class="icon-btn input-wrap__toggle" [attr.aria-controls]="inputId()"
        [attr.aria-label]="visible() ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'" (click)="visible.set(!visible())">
        <app-icon [name]="visible() ? 'eye-off' : 'eye'" [size]="20" />
      </button>
    </div>
    <span class="sr-only" aria-live="polite">{{ visible() ? 'Mật khẩu đang hiện' : '' }}</span>
    @if (capsLock()) {
      <p class="field__hint caps" [id]="inputId() + '-caps'" aria-live="polite"><app-icon name="warning" [size]="16" />Caps Lock đang bật</p>
    }
    @if (error(); as e) {
      <p class="field__error" [id]="inputId() + '-error'"><app-icon name="critical" [size]="16" />{{ e }}</p>
    }
  `,
  styles: `.caps { display: flex; align-items: center; gap: 6px; color: var(--warning-text); font-weight: 500; }`,
})
export class PasswordField {
  readonly control = input.required<FormControl<string>>();
  readonly inputId = input.required<string>();
  readonly label = input.required<string>();
  readonly autocomplete = input<'current-password' | 'new-password'>('current-password');
  readonly hint = input<string | null>(null);
  readonly error = input<string | null>(null);
  /** id của phần mô tả bên ngoài (ví dụ danh sách quy tắc mật khẩu). */
  readonly describedByExtra = input<string | null>(null);

  protected readonly visible = signal(false);
  protected readonly capsLock = signal(false);
  private readonly input = viewChild.required<ElementRef<HTMLInputElement>>('input');

  protected readonly describedBy = computed(() => {
    const id = this.inputId();
    const ids = [
      this.hint() ? `${id}-hint` : null,
      this.describedByExtra(),
      this.capsLock() ? `${id}-caps` : null,
      this.error() ? `${id}-error` : null,
    ].filter(Boolean);
    return ids.length ? ids.join(' ') : null;
  });

  hide(): void {
    this.visible.set(false);
  }

  focus(): void {
    this.input().nativeElement.focus();
  }

  protected checkCaps(event: KeyboardEvent): void {
    if (typeof event.getModifierState === 'function') this.capsLock.set(event.getModifierState('CapsLock'));
  }
}
