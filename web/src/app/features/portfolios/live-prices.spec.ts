import { Component, computed, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LivePrice } from './live-price';
import { withLivePrices } from './live-prices';
import { totalPositions, valuePosition } from './positions';

const usd = (amount: number) => ({ amount, currency: 'USD' });
const position = (symbol: string, quantity: number, averageCost: number, marketPrice: number) => ({
  symbol,
  quantity,
  reservedQuantity: 0,
  availableQuantity: quantity,
  averageCost,
  marketPrice,
});

describe('withLivePrices', () => {
  const loaded = signal([position('MSFT', 10, 400, 420), position('AAPL', 5, 240, 230)]);
  const live = { prices: signal<Record<string, ReturnType<typeof usd>>>({}), receivedAt: signal<number | null>(null) };
  const requestedAt = signal(1_000);
  const positions = withLivePrices(loaded, requestedAt, live, (p, marketPrice) => ({ ...p, marketPrice }));
  const totals = computed(() => totalPositions(positions().map(valuePosition)));

  beforeEach(() => {
    live.prices.set({});
    live.receivedAt.set(null);
    requestedAt.set(1_000);
  });

  it('updates value and P&L from a tick, and the totals stay the sum of the rows', () => {
    expect(totals()).toEqual({ marketValue: 5_350, costBasis: 5_200, unrealisedPnl: 150 });

    live.prices.set({ MSFT: usd(421.5), AAPL: usd(229) });
    live.receivedAt.set(2_000);

    const rows = positions().map(valuePosition);
    expect(rows.map((r) => r.unrealisedPnl)).toEqual([215, -55]);
    expect(totals()).toEqual({ marketValue: 5_360, costBasis: 5_200, unrealisedPnl: 160 });
  });

  it('keeps the loaded price of an instrument the tick does not mention', () => {
    live.prices.set({ MSFT: usd(421) });
    live.receivedAt.set(2_000);

    expect(positions().map((p) => p.marketPrice)).toEqual([421, 230]);
  });

  it('prefers prices loaded after the last tick, as happens while the stream is down', () => {
    live.prices.set({ MSFT: usd(300) });
    live.receivedAt.set(2_000);
    requestedAt.set(3_000);

    expect(positions()[0].marketPrice).toBe(420);
  });
});

@Component({
  imports: [LivePrice],
  template: `<app-live-price [symbol]="symbol()" [price]="price()" currency="USD" />`,
})
class Host {
  readonly symbol = signal('MSFT');
  readonly price = signal(420);
}

describe('LivePrice', () => {
  let fixture: ComponentFixture<Host>;

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
  });

  const element = () => (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('.price')!;

  async function show(price: number, symbol = 'MSFT'): Promise<HTMLElement> {
    fixture.componentInstance.symbol.set(symbol);
    fixture.componentInstance.price.set(price);
    await fixture.whenStable();
    return element();
  }

  it('shows no move for the first price', () => {
    expect(element().textContent).toContain('$420.00');
    expect(element().dataset['move']).toBeUndefined();
  });

  it('says the direction with an arrow and a word, not only a colour', async () => {
    expect((await show(421)).textContent).toMatch(/▲\s*up to\s*\$421\.00/);
    expect((await show(420.5)).textContent).toMatch(/▼\s*down to\s*\$420\.50/);
  });

  it('restarts the highlight on every change by replacing the element', async () => {
    const first = await show(421);

    expect(await show(422)).not.toBe(first);
  });

  it('ignores a change too small to see', async () => {
    expect((await show(420.001)).dataset['move']).toBeUndefined();
  });

  it('shows no move when a recycled row gets another instrument', async () => {
    expect((await show(230, 'AAPL')).dataset['move']).toBeUndefined();
  });
});
