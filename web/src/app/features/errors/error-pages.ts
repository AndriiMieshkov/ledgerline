import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { EmptyState } from '../../shared/ui/empty-state';

@Component({
  selector: 'app-forbidden-page',
  imports: [EmptyState, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-empty-state title="Not available for your role" message="Ask an administrator if you need access.">
      <a routerLink="/">Back to portfolios</a>
    </app-empty-state>
  `,
})
export class ForbiddenPage {}

@Component({
  selector: 'app-not-found-page',
  imports: [EmptyState, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-empty-state title="Page not found">
      <a routerLink="/">Back to portfolios</a>
    </app-empty-state>
  `,
})
export class NotFoundPage {}
