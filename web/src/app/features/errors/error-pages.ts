import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18n } from '../../core/i18n/i18n';
import { EmptyState } from '../../shared/ui/empty-state';

@Component({
  selector: 'app-forbidden-page',
  imports: [EmptyState, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-empty-state [page]="true" [title]="t().errors.forbiddenTitle" [message]="t().errors.forbiddenMessage">
      <a routerLink="/">{{ t().errors.back }}</a>
    </app-empty-state>
  `,
})
export class ForbiddenPage {
  protected readonly t = inject(I18n).t;
}

@Component({
  selector: 'app-not-found-page',
  imports: [EmptyState, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-empty-state [page]="true" [title]="t().errors.notFoundTitle">
      <a routerLink="/">{{ t().errors.back }}</a>
    </app-empty-state>
  `,
})
export class NotFoundPage {
  protected readonly t = inject(I18n).t;
}
