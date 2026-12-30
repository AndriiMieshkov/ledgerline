import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { ApiError } from '../../core/http/api-error';
import { InstrumentView, OrderView, PositionView } from '../portfolios/portfolio.adapter';
import { PortfolioApi } from '../portfolios/portfolio.api';
import { OrderTicket } from './order-ticket';

const instruments: InstrumentView[] = [
  { symbol: 'MSFT', name: 'Microsoft Corp.', referencePrice: 420, currency: 'USD' },
  { symbol: 'AAPL', name: 'Apple Inc.', referencePrice: 230, currency: 'USD' },
];
const positions: PositionView[] = [
  { symbol: 'MSFT', quantity: 10, reservedQuantity: 2, availableQuantity: 8, averageCost: 400, marketPrice: 420 },
];
const filled: OrderView = {
  id: 'o-1',
  symbol: 'MSFT',
  side: 'Buy',
  type: 'Market',
  quantity: 2,
  limitPrice: null,
  fillPrice: 420,
  status: 'Filled',
  rejectionCode: null,
  createdAt: '2026-12-20T10:00:00Z',
  version: 'AAAAAAAAB9E=',
  isOpen: false,
};

describe('OrderTicket', () => {
  let fixture: ComponentFixture<OrderTicket>;
  let placeOrder: ReturnType<typeof vi.fn>;

  beforeEach(async () => {
    placeOrder = vi.fn().mockReturnValue(of(filled));
    await TestBed.configureTestingModule({
      imports: [OrderTicket],
      providers: [{ provide: PortfolioApi, useValue: { placeOrder } }],
    }).compileComponents();
    fixture = TestBed.createComponent(OrderTicket);
    fixture.componentRef.setInput('portfolioId', 'p-1');
    fixture.componentRef.setInput('currency', 'USD');
    fixture.componentRef.setInput('instruments', instruments);
    fixture.componentRef.setInput('availableCash', 5_000);
    fixture.componentRef.setInput('positions', positions);
    await fixture.whenStable();
  });

  const root = () => fixture.nativeElement as HTMLElement;
  const text = () => root().textContent ?? '';
  const button = () => root().querySelector<HTMLButtonElement>('button[type=submit]')!;

  async function set(selector: string, value: string): Promise<void> {
    const element = root().querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
    element.value = value;
    // Signal Forms listens for `input` on selects too (browsers fire it before `change`).
    element.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    root().querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('places a market buy with the idempotency key created when the ticket opened', async () => {
    const placed = vi.fn();
    fixture.componentInstance.placed.subscribe(placed);
    await set('#ticket-symbol', 'MSFT');
    await set('#ticket-quantity', '2');

    await submit();

    expect(placeOrder).toHaveBeenCalledTimes(1);
    const [request, key] = placeOrder.mock.calls[0];
    expect(request).toEqual({
      portfolioId: 'p-1',
      symbol: 'MSFT',
      side: 'Buy',
      type: 'Market',
      quantity: 2,
      limitPrice: null,
    });
    expect(key).toMatch(/^[0-9a-f-]{36}$/);
    expect(placed).toHaveBeenCalledWith(filled);
  });

  it('requires a limit price only for limit orders and shows the field only then', async () => {
    await set('#ticket-symbol', 'MSFT');
    expect(root().querySelector('#ticket-limit')).toBeNull();

    await set('#ticket-type', 'Limit');
    await submit();

    expect(placeOrder).not.toHaveBeenCalled();
    expect(text()).toContain('A limit order needs a limit price.');
  });

  it('checks a buy against the available cash at the reference or limit price', async () => {
    await set('#ticket-symbol', 'MSFT');
    await set('#ticket-quantity', '12'); // 12 × 420 = 5,040 > 5,000

    await submit();

    expect(placeOrder).not.toHaveBeenCalled();
    expect(text()).toContain('The estimated cost is more than the available cash.');

    await set('#ticket-type', 'Limit');
    await set('#ticket-limit', '400'); // 12 × 400 = 4,800
    await submit();
    expect(placeOrder).toHaveBeenCalledTimes(1);
  });

  it('checks a sell against the shares that are not already reserved', async () => {
    await set('#ticket-symbol', 'MSFT');
    root().querySelector<HTMLInputElement>('input[value=Sell]')!.click();
    await fixture.whenStable();
    expect(button().textContent).toContain('Place sell order');
    await set('#ticket-quantity', '9');

    await submit();

    expect(placeOrder).not.toHaveBeenCalled();
    expect(text()).toContain('You can sell at most 8.');
  });

  it('puts server field errors on the matching fields', async () => {
    placeOrder.mockReturnValue(
      throwError(
        () => new ApiError(400, 'validation_failed', 'Validation failed.', { quantity: ['Too many shares.'] }),
      ),
    );
    await set('#ticket-symbol', 'MSFT');
    await set('#ticket-quantity', '2');

    await submit();

    const field = root().querySelector('#ticket-quantity')!.closest('.field')!;
    expect(field.textContent).toContain('Too many shares.');
  });

  it('shows a rule failure above the button and uses a new key next time', async () => {
    placeOrder.mockReturnValueOnce(
      throwError(() => new ApiError(422, 'portfolio.position_limit_exceeded', 'The position limit would be exceeded.')),
    );
    await set('#ticket-symbol', 'MSFT');
    await set('#ticket-quantity', '2');

    await submit();
    expect(root().querySelector('[role=alert]')?.textContent).toContain('The position limit would be exceeded.');

    await submit();
    expect(placeOrder.mock.calls[1][1]).not.toBe(placeOrder.mock.calls[0][1]);
  });

  it('reuses the same key when retrying after no response', async () => {
    placeOrder.mockReturnValueOnce(throwError(() => ApiError.network()));
    await set('#ticket-symbol', 'MSFT');
    await set('#ticket-quantity', '2');

    await submit();
    await submit();

    expect(placeOrder).toHaveBeenCalledTimes(2);
    expect(placeOrder.mock.calls[1][1]).toBe(placeOrder.mock.calls[0][1]);
  });

  it('asks the page to reload on a 409 conflict', async () => {
    const conflict = vi.fn();
    fixture.componentInstance.conflict.subscribe(conflict);
    placeOrder.mockReturnValue(throwError(() => new ApiError(409, 'concurrency.conflict', 'Changed elsewhere.')));
    await set('#ticket-symbol', 'MSFT');
    await set('#ticket-quantity', '1');

    await submit();

    expect(conflict).toHaveBeenCalled();
    expect(text()).toContain('Reload it and try again.');
  });

  it('disables the button while the order is being sent', async () => {
    const response = new Subject<OrderView>();
    placeOrder.mockReturnValue(response);
    await set('#ticket-symbol', 'MSFT');
    await set('#ticket-quantity', '1');

    root().querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    expect(button().disabled).toBe(true);
    expect(button().textContent).toContain('Sending…');

    response.next(filled);
    response.complete();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
    expect(button().disabled).toBe(false);
  });
});
