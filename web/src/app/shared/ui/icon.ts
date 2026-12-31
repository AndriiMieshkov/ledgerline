import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** One set, drawn on a 16-pixel grid with the same stroke, so icons look related next to each other. */
const PATHS = {
  'arrow-left': 'M13 8H3M7 4 3 8l4 4',
  'chevron-left': 'M10 4 6 8l4 4',
  'chevron-right': 'M6 4l4 4-4 4',
  plus: 'M8 3v10M3 8h10',
  close: 'M4 4l8 8M12 4l-8 8',
  check: 'M3 8.5 6.5 12 13 5',
  warning: 'M8 2.5 14 13.5H2ZM8 6.75v3M8 11.6v.1',
  briefcase: 'M2.5 5.5h11v8h-11ZM5.5 5.5v-2h5v2M2.5 9h11',
  trade: 'M3 5h10M10.5 2.5 13 5l-2.5 2.5M13 11H3M5.5 8.5 3 11l2.5 2.5',
  'sign-out': 'M6.5 3H3v10h3.5M10 5l3 3-3 3M13 8H6.5',
  bell: 'M4 11V7a4 4 0 0 1 8 0v4l1 1.5H3ZM6.75 14.25h2.5',
} as const;

export type IconName = keyof typeof PATHS;

/** Decoration only: the text or aria-label beside it carries the meaning. */
@Component({
  selector: 'app-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<svg viewBox="0 0 16 16" aria-hidden="true"><path [attr.d]="path()" /></svg>`,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
    }
    svg {
      width: 1rem;
      height: 1rem;
      fill: none;
      stroke: currentColor;
      stroke-width: 1.5;
      stroke-linecap: round;
      stroke-linejoin: round;
    }
  `,
})
export class Icon {
  readonly name = input.required<IconName>();
  protected readonly path = computed(() => PATHS[this.name()]);
}
