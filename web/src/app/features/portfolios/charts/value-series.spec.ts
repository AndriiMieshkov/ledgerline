import {
  changeOver,
  extend,
  linePath,
  nearest,
  niceTicks,
  scaleFor,
  timeTicks,
  ValueHistory,
  withCurrent,
} from './value-series';

const MINUTE = 60_000;
const at = (minute: number, value: number) => ({ at: minute * MINUTE, value });

describe('value series', () => {
  it('adds a streamed value once per step and drops what left the range', () => {
    const hour: ValueHistory = { range: 'Hour', stepMs: MINUTE, points: [at(100, 1), at(159, 2)] };

    expect(extend(hour, at(159.5, 3))).toBe(hour);
    expect(extend(hour, at(161, 3)).points).toEqual([at(159, 2), at(161, 3)]);
  });

  it('ends in the current value, even if stored points are ahead of this clock', () => {
    expect(withCurrent([at(1, 10), at(5, 20)], at(3, 15))).toEqual([at(1, 10), at(3, 15)]);
  });

  it('measures the change from the first point, without floating-point noise', () => {
    expect(changeOver([at(0, 0.1), at(1, 5), at(2, 0.3)])).toEqual({ amount: 0.2, ratio: 2, since: 0 });
    expect(changeOver([at(0, 200), at(1, 150)])).toMatchObject({ amount: -50, ratio: -0.25 });
    expect(changeOver([at(0, 200)])).toBeNull();
    expect(changeOver([at(0, 0), at(1, 5)])?.ratio).toBe(0);
  });

  it('picks round ticks inside the range', () => {
    expect(niceTicks(98_200, 101_900, 4)).toEqual([99_000, 100_000, 101_000]);
    expect(niceTicks(97_080, 97_980, 4)).toEqual([97_250, 97_500, 97_750]);
    expect(niceTicks(0.05, 0.42, 4)).toEqual([0.1, 0.2, 0.3, 0.4]);
    expect(niceTicks(5, 5, 4)).toEqual([5]);
  });

  it('picks round local times, whatever the time zone', () => {
    const local = (hours: number, minutes: number) => new Date(2026, 11, 29, hours, minutes).getTime();

    expect(timeTicks(local(11, 7), local(12, 7), 4)).toEqual([
      local(11, 15),
      local(11, 30),
      local(11, 45),
      local(12, 0),
    ]);
    expect(timeTicks(local(1, 38), local(23, 0), 4)).toEqual([local(6, 0), local(12, 0), local(18, 0)]);
    expect(timeTicks(local(12, 0), local(12, 0), 4)).toEqual([local(12, 0)]);
  });

  it('scales to the plot with room above and below', () => {
    const points = [at(0, 100), at(10, 200)];
    const scale = scaleFor(points);

    expect([scale.x(0), scale.x(10 * MINUTE)]).toEqual([0, 100]);
    expect(scale.y(200)).toBeGreaterThan(0);
    expect(scale.y(100)).toBeLessThan(100);
    expect(scale.y(200)).toBeLessThan(scale.y(100));
    expect(linePath(points, scale)).toMatch(/^M0\.000 [\d.]+L100\.000 [\d.]+$/);
  });

  it('draws a flat line in the middle', () => {
    expect(scaleFor([at(0, 100_000), at(1, 100_000)]).y(100_000)).toBe(50);
  });

  it('finds the point closest in time', () => {
    const points = [at(0, 1), at(10, 2), at(100, 3)];

    expect([-1, 0, 0.04, 0.06, 0.5, 0.6, 1, 2].map((x) => nearest(points, x))).toEqual([0, 0, 0, 1, 1, 2, 2, 2]);
  });
});
