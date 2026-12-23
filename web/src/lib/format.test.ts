import { describe, expect, it } from 'vitest'
import { toPeriod } from '../components/PeriodFields'
import { countryName, countryOptions } from './countries'
import { addMonths, formatDay, formatMonth, formatDate, formatLongDate, formatResult, formatSigned, parseDate, shortDate, toIsoDate } from './format'

describe('datas', () => {
  it('a data da API não muda de dia ao ir e voltar', () => {
    expect(toIsoDate(parseDate('2026-12-20'))).toBe('2026-12-20')
    expect(formatDate('2026-12-20')).toBe('20/12/2026')
    expect(formatLongDate('2026-12-20')).toBe('Domingo, 20 de dezembro')
  })

  it('o período só vale completo e com o fim depois do início', () => {
    const [first, last] = [parseDate('2026-01-01'), parseDate('2026-12-31')]
    expect(toPeriod({ startsOn: first, endsOn: last })).toEqual({ startsOn: '2026-01-01', endsOn: '2026-12-31' })
    expect(toPeriod({ startsOn: first, endsOn: first })).not.toBeNull()
    expect(toPeriod({ startsOn: last, endsOn: first })).toBeNull()
    expect(toPeriod({ startsOn: first, endsOn: null })).toBeNull()
    expect(toPeriod({ startsOn: first, endsOn: new Date('inválida') })).toBeNull()
  })
})

describe('placar', () => {
  it.each([
    [{ scoreA: 5, scoreB: 3, difference: 2 }, '5 x 3'],
    [{ scoreA: null, scoreB: null, difference: 2 }, 'Time A por 2'],
    [{ scoreA: null, scoreB: null, difference: -1 }, 'Time B por 1'],
    [{ scoreA: null, scoreB: null, difference: 0 }, 'Empate'],
    [{ scoreA: null, scoreB: null, difference: null }, null],
  ])('%o vira %s', (game, text) => {
    expect(formatResult(game, { A: { name: 'Time A' }, B: { name: 'Time B' } })).toBe(text)
  })

  it('mostra o sinal do saldo', () => {
    expect([3, 0, -2].map(formatSigned)).toEqual(['+3', '0', '−2'])
  })
})

it('todo país da lista tem nome em português', () => {
  expect(countryName('BR')).toBe('Brasil')
  expect(countryOptions.filter(({ value, label }) => value === label)).toEqual([])
})

it('anda pelos meses, inclusive na virada do ano', () => {
  expect([addMonths('2026-12', 1), addMonths('2026-01', -1)]).toEqual(['2027-01', '2025-12'])
  expect([formatMonth('2026-12'), formatDay('2026-12-06')]).toEqual(['dezembro de 2026', '06/12'])
  expect(shortDate('2026-12-13')).toEqual({ day: '13/12', weekday: 'Dom' })
})
