import { Typography } from '@tessera-ts/assets'
import { formatMoney } from '../../lib/format'
import { CREDIT, DEBT } from './moneyColors'

/** Valor com cor e sinal: a cor sozinha não diz se é dívida. */
export function Balance({ value, fontSize }: { value: number; fontSize?: number }) {
  const color = value < 0 ? DEBT : value > 0 ? CREDIT : undefined
  return <Typography component="span" fontWeight={700} fontSize={fontSize} textColor={color}>{formatMoney(value)}</Typography>
}
