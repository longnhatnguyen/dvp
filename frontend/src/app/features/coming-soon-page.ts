import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ComingSoon } from '../shared/coming-soon';

/** Trang module chưa có dữ liệu (Function List): nội dung lấy từ route data `heading`, `text`. */
@Component({
  selector: 'app-coming-soon-page',
  imports: [ComingSoon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<app-coming-soon [heading]="heading()" [text]="text()" />`,
})
export class ComingSoonPage {
  readonly heading = input.required<string>();
  readonly text = input('');
}
