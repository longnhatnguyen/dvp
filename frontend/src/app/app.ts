import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { DashboardState } from './core/dashboard-state';
import { formatDate } from './core/format';
import { TABS } from './core/tabs';
import { ThemeService } from './core/theme';
import { FilterBar } from './layout/filter-bar';
import { Icon } from './shared/icon';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, FilterBar, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly tabs = TABS;
  protected readonly theme = inject(ThemeService);
  private readonly state = inject(DashboardState);

  protected readonly meta = computed(() => (this.state.meta.hasValue() ? this.state.meta.value() : undefined));
  protected readonly dataAsOf = computed(() => {
    const m = this.meta();
    return m ? formatDate(m.dataEnd) : null;
  });
}
