import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthFacade } from './core/auth/auth.facade';
import { SessionStore } from './core/auth/session.store';
import { ToastOutlet } from './shared/ui/toast-outlet';

interface NavItem {
  readonly path: string;
  readonly label: string;
  readonly roles: readonly string[];
}

/** Navigation by role. Hiding a link is convenience; the API and the route guards decide. */
const NAVIGATION: readonly NavItem[] = [
  { path: '/portfolios', label: 'Portfolios', roles: ['viewer', 'trader', 'admin'] },
  { path: '/trade', label: 'Trade', roles: ['trader'] },
];

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ToastOutlet],
  templateUrl: './app.html',
  styleUrl: './app.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  protected readonly session = inject(SessionStore);
  private readonly auth = inject(AuthFacade);

  protected readonly navigation = computed(() =>
    NAVIGATION.filter((item) => item.roles.some((role) => this.session.roles().includes(role))),
  );

  protected signOut(): void {
    this.auth.signOut().subscribe();
  }
}
