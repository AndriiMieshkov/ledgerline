import { TickWatch } from './tick-watch';

describe('TickWatch', () => {
  it('asks for nothing while nothing is due', () => {
    expect(new TickWatch().shouldAsk([], 1)).toBe(false);
  });

  it('asks once per tick, even when the reloaded item is still due', () => {
    const watch = new TickWatch();

    expect(watch.shouldAsk(['a'], 1)).toBe(true);
    expect(watch.shouldAsk(['a'], 1)).toBe(false);
    expect(watch.shouldAsk(['a'], 2)).toBe(true);
  });

  it('gives up on an item that never settles, until it stops being due and is due again', () => {
    const watch = new TickWatch();
    expect([1, 2, 3, 4, 5].map((tick) => watch.shouldAsk(['a'], tick))).toEqual([true, true, true, false, false]);

    expect(watch.shouldAsk([], 6)).toBe(false);
    expect(watch.shouldAsk(['a'], 7)).toBe(true);
  });
});
