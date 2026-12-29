import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { ConnectionStatus } from '../../core/market/price.model';
import { PriceStore } from '../../core/market/price.store';
import { ValueHistory } from './charts/value-series';
import { PortfolioDashboard } from './portfolio-dashboard';
import { PortfolioDetail, PositionView } from './portfolio.adapter';
import { PortfolioApi } from './portfolio.api';

const MINUTE = 60_000;
const NOW = Date.UTC(2026, 11, 29, 12);
const portfolio: PortfolioDetail = {
  id: 'p-1',
  name: 'Growth',
  currency: 'USD',
  cash: 1_000,
  availableCash: 1_000,
  reservedCash: 0,
  positionCount: 1,
  maxPositionValue: 25_000,
  positions: [],
};
const msft = (marketPrice: number): PositionView[] => [
  { symbol: 'MSFT', quantity: 10, reservedQuantity: 0, availableQuantity: 10, averageCost: 90, marketPrice },
];
const day: ValueHistory = {
  range: 'Day',
  stepMs: 10 * MINUTE,
  points: [
    { at: NOW - (24 * 60 - 10) * MINUTE, value: 1_600 },
    { at: NOW - 5 * MINUTE, value: 1_900 },
  ],
};
const hour: ValueHistory = { range: 'Hour', stepMs: MINUTE, points: [{ at: NOW - 30 * MINUTE, value: 2_500 }] };

describe('PortfolioDashboard', () => {
  let fixture: ComponentFixture<PortfolioDashboard>;
  const status = signal<ConnectionStatus>('live');
  const valueHistory = vi.fn();

  const text = (selector: string) =>
    (fixture.nativeElement as HTMLElement).querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();
  const plot = () => (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('.plot')!;

  async function price(marketPrice: number, pricedAt = NOW): Promise<void> {
    fixture.componentRef.setInput('positions', msft(marketPrice));
    fixture.componentRef.setInput('pricedAt', pricedAt);
    await fixture.whenStable();
  }

  async function choose(name: string): Promise<void> {
    (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>(`input[aria-label="${name}"]`)!.click();
    await fixture.whenStable();
  }

  beforeEach(async () => {
    status.set('live');
    valueHistory.mockReset().mockReturnValue(of(day));
    await TestBed.configureTestingModule({
      imports: [PortfolioDashboard],
      providers: [
        { provide: PortfolioApi, useValue: { valueHistory } },
        { provide: PriceStore, useValue: { status } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(PortfolioDashboard);
    fixture.componentRef.setInput('portfolio', portfolio);
    await price(100);
  });

  it('leads with the total and its change over the past day', () => {
    expect(text('[data-testid=total-value]')).toBe('$2,000.00');
    expect(text('[data-testid=value-change]')).toBe('▲Up $400.00 (25.00%) past day');
  });

  it('follows a tick in the total, change and allocation without a request', async () => {
    await price(50);

    expect(text('[data-testid=total-value]')).toBe('$1,500.00');
    expect(text('[data-testid=value-change]')).toBe('▼Down $100.00 (6.25%) past day');
    expect(text('[data-part=MSFT]')).toContain('33.3%');
    expect(valueHistory).toHaveBeenCalledTimes(1);
  });

  it('continues the line with streamed values, one per step', async () => {
    expect(plot().getAttribute('aria-valuemax')).toBe('3');

    await price(101, NOW + 2 * MINUTE);
    expect(plot().getAttribute('aria-valuemax')).toBe('3');

    await price(102, NOW + 6 * MINUTE);
    await price(103, NOW + 7 * MINUTE);
    expect(plot().getAttribute('aria-valuemax')).toBe('4');
  });

  it('keeps the old line and its label while another range loads', async () => {
    const next = new Subject<ValueHistory>();
    valueHistory.mockReturnValue(next);
    // Not whenStable: that would wait for the request held open here.
    void choose('Past hour');
    TestBed.tick();

    expect(valueHistory).toHaveBeenLastCalledWith('p-1', 'Hour');
    expect(text('[data-testid=value-change]')).toContain('past day');

    next.next(hour);
    next.complete();
    await fixture.whenStable();
    // Half an hour of data must not be called "past hour".
    expect(text('[data-testid=value-change]')).toMatch(/^▼Down \$500\.00 \(20\.00%\) since /);
  });

  it('says when the history cannot be loaded, and keeps the total', async () => {
    valueHistory.mockReturnValue(throwError(() => new Error('down')));
    await choose('Past week');

    expect(text('.empty')).toBe('The value history could not be loaded.');
    expect(text('[data-testid=total-value]')).toBe('$2,000.00');
  });

  it('loads the history again after the stream was down', async () => {
    status.set('offline');
    await fixture.whenStable();
    status.set('live');
    await fixture.whenStable();

    expect(valueHistory).toHaveBeenCalledTimes(2);
  });

  it('reads single values with the keyboard', async () => {
    const press = async (key: string) => {
      plot().dispatchEvent(new KeyboardEvent('keydown', { key }));
      await fixture.whenStable();
      return plot().getAttribute('aria-valuetext');
    };

    expect(plot().getAttribute('aria-valuetext')).toContain('$2,000.00');
    expect(await press('ArrowLeft')).toContain('$1,900.00');
    expect(await press('Home')).toContain('$1,600.00');
    expect(await press('ArrowLeft')).toContain('$1,600.00');
    expect(await press('End')).toContain('$2,000.00');
  });

  it('offers the same values as a table, newest first', () => {
    const rows = [...(fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr')].map((row) => row.textContent);

    expect(rows).toHaveLength(3);
    expect(rows[0]).toContain('$2,000.00');
    expect(rows[2]).toContain('$1,600.00');
  });
});
