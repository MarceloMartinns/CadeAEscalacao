import { Select } from '@tessera-ts/assets'
import { useSearchParams } from 'react-router'
import type { ChampionshipDetails } from '../../api/types'
import { toIsoDate } from '../../lib/format'

const ALL = 'todas'
const PARAM = 'temporada'

/**
 * Escolha da temporada: começa na atual e fica no endereço (`?temporada=`), por isso vale para todas as abas do campeonato.
 * `search` vai no fim do endereço da consulta; `seasonId` fica vazio em "Todos os jogos"; `includes` diz se um dia é da temporada escolhida.
 */
export function useSeasonFilter({ seasons }: ChampionshipDetails) {
  const [params, setParams] = useSearchParams()
  const today = toIsoDate(new Date())
  const chosen = params.get(PARAM)
  const season = chosen === ALL ? undefined
    : seasons.find((s) => s.id === chosen) ?? seasons.find((s) => s.startsOn <= today && s.endsOn >= today) ?? seasons[0]

  function choose(value: string | null) {
    if (!value) return
    setParams((current) => {
      const next = new URLSearchParams(current)
      next.set(PARAM, value)
      return next
    }, { replace: true })
  }

  return {
    seasonId: season?.id,
    search: season ? `?seasonId=${season.id}` : '',
    includes: (date: string) => !season || (season.startsOn <= date && season.endsOn >= date),
    filter: seasons.length > 0 && (
      <Select
        label="Temporada" size="small" width={240} value={season?.id ?? ALL} onChange={choose}
        options={[...seasons.map((s) => ({ value: s.id, label: s.name })), { value: ALL, label: 'Todos os jogos' }]}
      />
    ),
  }
}
