import { Typography } from '@tessera-ts/assets'
import { useGet } from '../../api/client'
import type { PlayerStatsRow } from '../../api/types'
import { Async } from '../../components/Async'
import { PlayerButton } from '../../components/PlayerProfile'
import { Section } from '../../components/Section'
import { StatsTable } from '../../components/StatsTable'
import type { ChampionshipTabProps } from './ChampionshipPage'
import { useSeasonFilter } from './useSeasonFilter'

/** Artilheiros, assistências e cartões da temporada. */
export function StatsTab({ championship }: ChampionshipTabProps) {
  const { search, seasonId, filter } = useSeasonFilter(championship)
  const scope = { clubId: championship.clubId, championshipId: championship.id, seasonId }
  const query = useGet<PlayerStatsRow[]>(`/api/championships/${championship.id}/stats${search}`)
  return (
    <Section title="Gols, assistências e cartões" icon="star" description="Primeiro os artilheiros. Clique no título de uma coluna para ordenar por ela e em um nome para ver a ficha." actions={filter}>
      <Async query={query}>
        {(rows) => (
          <StatsTable
            lines={rows.map(({ person, ...counts }) => ({ id: person.id, name: person.name, ...counts }))}
            highlighted={championship.myId}
            renderName={(line) => (
              <PlayerButton scope={scope} person={rows.find((r) => r.person.id === line.id)!.person}><Typography component="span" fontWeight={600} fontSize={14}>{line.name}</Typography></PlayerButton>
            )}
          />
        )}
      </Async>
    </Section>
  )
}
