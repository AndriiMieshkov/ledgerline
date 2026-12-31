import { computed, inject, Injectable } from '@angular/core';
import { I18n, Language } from './i18n';

/** US figures ($1,234.50) with day-first dates and a 24-hour clock in English. */
const LOCALES: Readonly<Record<Language, { readonly numbers: string; readonly dates: string }>> = {
  en: { numbers: 'en-US', dates: 'en-GB' },
  pl: { numbers: 'pl-PL', dates: 'pl-PL' },
};

const TIME = { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' } as const;
const DATE_STYLES = {
  time: TIME,
  day: { day: 'numeric', month: 'short' },
  dayTime: { day: 'numeric', month: 'short', ...TIME },
  weekday: { weekday: 'long', day: 'numeric', month: 'long' },
  full: { day: 'numeric', month: 'short', year: 'numeric', ...TIME },
} as const satisfies Record<string, Intl.DateTimeFormatOptions>;

export type DateStyle = keyof typeof DATE_STYLES;

/**
 * Money, numbers and times in the current language. Angular's pipes take their locale once, at
 * start-up; these read a signal, so a change of language reformats every figure on screen.
 */
@Injectable({ providedIn: 'root' })
export class Formats {
  private readonly language = inject(I18n).language;

  /** Creating an Intl formatter is slow and prices tick every two seconds, so each is made once. */
  private readonly cache = computed(() => {
    const { numbers, dates } = LOCALES[this.language()];
    const numberFormats = new Map<string, Intl.NumberFormat>();
    const dateFormats = new Map<DateStyle, Intl.DateTimeFormat>();
    return {
      number: (options: Intl.NumberFormatOptions): Intl.NumberFormat =>
        remember(numberFormats, JSON.stringify(options), () => new Intl.NumberFormat(numbers, options)),
      date: (style: DateStyle): Intl.DateTimeFormat =>
        remember(dateFormats, style, () => new Intl.DateTimeFormat(dates, DATE_STYLES[style])),
    };
  });

  money(value: number | null, currency: string, digits = 2): string {
    return value === null
      ? '—'
      : this.cache()
          .number({ style: 'currency', currency, currencyDisplay: 'narrowSymbol', ...exactly(digits) })
          .format(value);
  }

  percent(fraction: number, digits: number): string {
    return this.cache()
      .number({ style: 'percent', ...exactly(digits) })
      .format(fraction);
  }

  number(value: number): string {
    return this.cache().number({}).format(value);
  }

  date(at: number | string, style: DateStyle): string {
    return this.cache().date(style).format(new Date(at));
  }
}

function exactly(digits: number): Intl.NumberFormatOptions {
  // 'negative' leaves out the minus of an amount that rounds to zero.
  return { minimumFractionDigits: digits, maximumFractionDigits: digits, signDisplay: 'negative' };
}

function remember<K, V>(cache: Map<K, V>, key: K, create: () => V): V {
  let value = cache.get(key);
  if (value === undefined) {
    value = create();
    cache.set(key, value);
  }

  return value;
}
