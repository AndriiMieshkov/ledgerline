import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AlertStore } from './core/alerts/alert.store';
import { AuthFacade } from './core/auth/auth.facade';
import { I18n } from './core/i18n/i18n';
import { Messages } from './core/i18n/messages.en';
import { SessionStore } from './core/auth/session.store';
import { PriceStore } from './core/market/price.store';
import { Icon, IconName } from './shared/ui/icon';
import { ConnectionStatusBadge } from './shared/ui/connection-status';
import { LanguageToggle } from './shared/ui/language-toggle';
import { ThemeToggle } from './shared/ui/theme-toggle';
import { ToastOutlet } from './shared/ui/toast-outlet';

interface NavItem {
  readonly path: string;
  readonly page: keyof Messages['pages'];
  readonly icon: IconName;
  readonly roles: readonly string[];
}

/** Navigation by role. Hiding a link is convenience; the API and the route guards decide. */
const NAVIGATION: readonly NavItem[] = [
  { path: '/portfolios', page: 'portfolios', icon: 'briefcase', roles: ['viewer', 'trader', 'admin'] },
  { path: '/trade', page: 'trade', icon: 'trade', roles: ['trader'] },
  { path: '/alerts', page: 'alerts', icon: 'bell', roles: ['viewer', 'trader', 'admin'] },
];

@Component({
  selector: 'app-root',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    ConnectionStatusBadge,
    Icon,
    LanguageToggle,
    ThemeToggle,
    ToastOutlet,
  ],
  templateUrl: './app.html',
  styleUrl: './app.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  protected readonly t = inject(I18n).t;
  protected readonly session = inject(SessionStore);
  protected readonly prices = inject(PriceStore);
  private readonly auth = inject(AuthFacade);

  protected readonly navigation = computed(() =>
    NAVIGATION.filter((item) => item.roles.some((role) => this.session.roles().includes(role))),
  );

  constructor() {
    const userId = computed(() => this.session.user()?.id ?? null);
    this.prices.follow(userId);
    inject(AlertStore).follow(userId);
  }

  protected signOut(): void {
    this.auth.signOut().subscribe();
  }
}
