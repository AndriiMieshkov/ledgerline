import { Component, inject } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter, Router, TitleStrategy } from '@angular/router';
import { ApiError } from '../http/api-error';
import { describe as describeError } from '../errors/describe';
import { Formats } from './formats';
import { I18n, preferred } from './i18n';
import { en } from './messages.en';
import { pl } from './messages.pl';
import { page, TranslatedTitle } from './page-title';

/** Intl separates with no-break spaces, which are hard to see in a test. */
const plain = (text: string) => text.replace(/[\u00a0\u202f]/g, ' ');

function keys(node: object, path = ''): string[] {
  return Object.entries(node).flatMap(([key, value]) =>
    typeof value === 'object' && value !== null ? keys(value, `${path}${key}.`) : [`${path}${key}`],
  );
}

function empty(node: object, path = ''): string[] {
  return Object.entries(node).flatMap(([key, value]) =>
    typeof value === 'object' && value !== null
      ? empty(value, `${path}${key}.`)
      : value === ''
        ? [`${path}${key}`]
        : [],
  );
}

describe('languages', () => {
  it('have the same texts, none of them left empty', () => {
    expect(keys(pl).sort()).toEqual(keys(en).sort());
    // No connection label is shown before the first attempt.
    expect(empty(en)).toEqual(['shell.status.idle']);
    expect(empty(pl)).toEqual(['shell.status.idle']);
  });

  it.each([
    [['pl-PL', 'en-US'], 'pl'],
    [['de-DE', 'pl', 'en'], 'pl'],
    [['en-GB', 'pl'], 'en'],
    [['de-DE'], 'en'],
    [[], 'en'],
  ])('the browser languages %j start the app in %s', (languages, expected) => {
    expect(preferred(languages)).toBe(expected);
  });

  it('marks the page, so screen readers switch their voice', () => {
    const i18n = TestBed.inject(I18n);
    expect(document.documentElement.lang).toBe('en');

    i18n.use('pl');

    expect(document.documentElement.lang).toBe('pl');
  });
});

describe('Formats', () => {
  it('write figures and dates the way each language does', () => {
    const formats = TestBed.inject(Formats);
    const at = new Date(2026, 11, 30, 19, 5).getTime();
    const all = () =>
      [
        formats.money(99_802.12, 'USD'),
        formats.money(-197.88, 'USD'),
        formats.money(1500, 'USD', 0),
        formats.money(null, 'USD'),
        formats.percent(0.0094, 2),
        formats.percent(-0.0001, 1),
        formats.number(12_345),
        formats.date(at, 'time'),
        formats.date(at, 'dayTime'),
        formats.date(at, 'full'),
      ].map(plain);

    expect(all()).toEqual([
      '$99,802.12',
      '-$197.88',
      '$1,500',
      '—',
      '0.94%',
      '0.0%',
      '12,345',
      '19:05',
      '30 Dec, 19:05',
      '30 Dec 2026, 19:05',
    ]);

    TestBed.inject(I18n).use('pl');

    expect(all()).toEqual([
      '99 802,12 $',
      '-197,88 $',
      '1500 $',
      '—',
      '0,94%',
      '0,0%',
      '12 345',
      '19:05',
      '30 gru, 19:05',
      '30 gru 2026, 19:05',
    ]);
  });
});

describe('errors in words', () => {
  const unknownCode = new ApiError(400, 'some.new_code', 'A new rule failed.', {}, 'abc');

  it('are the server’s own words in English', () => {
    expect(describeError(unknownCode, en)).toBe('A new rule failed. (ref abc)');
  });

  it('are chosen by code in Polish, and never fall back to English', () => {
    expect(describeError(new ApiError(422, 'portfolio.insufficient_cash', 'Not enough…'), pl)).toBe(
      'Za mało dostępnych środków na to zlecenie.',
    );
    expect(describeError(unknownCode, pl)).toBe('Nie udało się wykonać żądania. (nr ref. abc)');
  });
});

describe('TranslatedTitle', () => {
  @Component({ template: `{{ t().alerts.title }}` })
  class AlertsStub {
    protected readonly t = inject(I18n).t;
  }

  it('names the page in the current language', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'alerts', title: page('alerts'), component: AlertsStub }]),
        { provide: TitleStrategy, useExisting: TranslatedTitle },
      ],
    });
    await TestBed.inject(Router).navigateByUrl('/alerts');
    TestBed.tick();
    expect(TestBed.inject(Title).getTitle()).toBe('Alerts · Ledgerline');

    TestBed.inject(I18n).use('pl');
    TestBed.tick();

    expect(TestBed.inject(Title).getTitle()).toBe('Alerty · Ledgerline');
  });
});
