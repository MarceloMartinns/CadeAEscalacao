import type { ClubRecord, RecordMark } from '../api/types'

/**
 * A marca que vale no filtro: a maior da temporada escolhida ou, sem temporada, a maior de todos os tempos.
 * Quem empata divide o recorde, do feito mais antigo para o mais novo. Nulo quando não há marca.
 */
export function bestOf(record: ClubRecord, seasonId: string | null): { value: number; holders: RecordMark[] } | null {
  const marks = record.marks.filter((m) => seasonId === null || m.seasonId === seasonId)
  if (marks.length === 0) return null
  const value = Math.max(...marks.map((m) => m.value))
  const holders = marks.filter((m) => m.value === value).sort((a, b) => (a.date ?? '9999').localeCompare(b.date ?? '9999'))
  return { value, holders }
}
