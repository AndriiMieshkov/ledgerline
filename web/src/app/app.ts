import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { distinctUntilChanged, filter, map, skip } from 'rxjs';
import { AlertStore } from './core/alerts/alert.store';
import { AuthFacade } from './core/auth/auth.facade';
import { I18n } from './core/i18n/i18n';
import { TranslatedTitle } from './core/i18n/page-title';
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
  protected readonly pageName = inject(TranslatedTitle).name;
  private readonly auth = inject(AuthFacade);
  private readonly injector = inject(Injector);
  private readonly main = viewChild.required<ElementRef<HTMLElement>>('main');

  protected readonly navigation = computed(() =>
    NAVIGATION.filter((item) => item.roles.some((role) => this.session.roles().includes(role))),
  );

  constructor() {
    const userId = computed(() => this.session.user()?.id ?? null);
    this.prices.follow(userId);
    inject(AlertStore).follow(userId);

    // A browser moves focus and says the title when it loads a page; the router does neither. The
    // first page is left alone, because there the browser did.
    inject(Router)
      .events.pipe(
        filter((event) => event instanceof NavigationEnd),
        map((event) => event.urlAfterRedirects.split(/[?#]/)[0]),
        distinctUntilChanged(),
        skip(1),
        takeUntilDestroyed(),
      )
      .subscribe(() => afterNextRender(() => this.focusMain(), { injector: this.injector }));
  }

  /** The skip link. Following `#main` itself would leave the page, as links resolve against <base>. */
  protected skipToMain(event: Event): void {
    event.preventDefault();
    this.focusMain();
  }

  private focusMain(): void {
    this.main().nativeElement.focus({ preventScroll: true });
  }

  protected signOut(): void {
    this.auth.signOut().subscribe();
  }
}
