import { describe, expect, it } from 'vitest'
import type { ClubRecord, RecordMark } from '../api/types'
import { ana, bia, caio } from '../test/fixtures'
import { bestOf } from './records'

const mark = (id: string, value: number, seasonId: string | null, date: string | null, person = ana): RecordMark => ({ id, person, value, seasonId, date })

describe('recordes', () => {
  const record: ClubRecord = {
    id: 'r1', title: 'Gols em 1 jogo',
    marks: [mark('m1', 8, 's2025', null, ana), mark('m2', 5, 's2026', '2026-03-01', bia), mark('m3', 5, 's2026', '2026-02-01', caio), mark('m4', 3, null, null)],
  }

  it('no total vale a maior marca de todos os tempos', () => {
    expect(bestOf(record, null)).toEqual({ value: 8, holders: [record.marks[0]] })
  })

  it('numa temporada vale a maior dela, e o empate fica com os dois, do feito mais antigo ao mais novo', () => {
    expect(bestOf(record, 's2026')).toEqual({ value: 5, holders: [record.marks[2], record.marks[1]] })
  })

  it('temporada sem marca não tem recorde', () => {
    expect(bestOf(record, 's2027')).toBeNull()
    expect(bestOf({ ...record, marks: [] }, null)).toBeNull()
  })
})
