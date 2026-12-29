import { PositionView } from './portfolio.adapter';
import { allocate, totalValue } from './portfolio-value';

const position = (symbol: string, quantity: number, marketPrice: number): PositionView => ({
  symbol,
  quantity,
  reservedQuantity: 0,
  availableQuantity: quantity,
  averageCost: marketPrice,
  marketPrice,
});

describe('portfolio value', () => {
  it('is cash plus positions at market price, reserved cash included', () => {
    expect(totalValue({ cash: 1_000 }, [position('MSFT', 10, 420), position('AAPL', 1, 0.1)])).toBe(5_200.1);
    expect(totalValue({ cash: 1_000 }, [])).toBe(1_000);
  });

  it('allocates in symbol order with cash last, and shares add up to one', () => {
    const parts = allocate(1_000, [position('MSFT', 10, 50), position('AAPL', 10, 250)]);

    expect(parts.map((p) => [p.label, p.value, p.share, p.slot])).toEqual([
      ['AAPL', 2_500, 0.625, 0],
      ['MSFT', 500, 0.125, 1],
      ['Cash', 1_000, 0.25, null],
    ]);
  });

  it('keeps order and colours when prices move', () => {
    const slots = (msft: number) =>
      allocate(0, [position('MSFT', 1, msft), position('AAPL', 1, 100)]).map((p) => [p.label, p.slot]);

    expect(slots(1)).toEqual(slots(1_000));
  });

  it('puts the smallest of more than eight holdings into Other', () => {
    const nine = 'ABCDEFGHI'.split('').map((symbol, i) => position(symbol, 1, 100 - i));
    const parts = allocate(0, nine);

    expect(parts.map((p) => p.label)).toEqual(['A', 'B', 'C', 'D', 'E', 'F', 'G', 'Other']);
    expect(parts.at(-1)?.value).toBe(93 + 92);
    expect(parts.reduce((sum, p) => sum + p.share, 0)).toBeCloseTo(1);
  });

  it('has nothing to allocate in an empty portfolio', () => {
    expect(allocate(0, [])).toEqual([]);
  });
});
