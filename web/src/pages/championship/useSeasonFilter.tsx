import { Select } from '@tessera-ts/assets'
import { useState } from 'react'
import type { ChampionshipDetails } from '../../api/types'
import { toIsoDate } from '../../lib/format'

const ALL = 'todas'

/** Escolha da temporada: começa na atual. `search` vai no fim do endereço da consulta; `seasonId` fica vazio em "Todos os jogos". */
export function useSeasonFilter({ seasons }: ChampionshipDetails) {
  const today = toIsoDate(new Date())
  const current = seasons.find((s) => s.startsOn <= today && s.endsOn >= today) ?? seasons[0]
  const [seasonId, setSeasonId] = useState(current?.id ?? ALL)
  return {
    seasonId: seasonId === ALL ? undefined : seasonId,
    search: seasonId === ALL ? '' : `?seasonId=${seasonId}`,
    filter: seasons.length > 0 && (
      <Select
        label="Temporada" size="small" width={240} value={seasonId} onChange={(value) => value && setSeasonId(value)}
        options={[...seasons.map((s) => ({ value: s.id, label: s.name })), { value: ALL, label: 'Todos os jogos' }]}
      />
    ),
  }
}
