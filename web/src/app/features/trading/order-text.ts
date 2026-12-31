import { Formats } from '../../core/i18n/formats';
import { OrderText } from '../../core/i18n/messages.en';
import { OrderView } from '../portfolios/portfolio.adapter';

/** An order as the texts take it. */
export function orderText({ side, quantity, symbol }: OrderView, format: Formats): OrderText {
  return { side, quantity: format.number(quantity), symbol };
}
