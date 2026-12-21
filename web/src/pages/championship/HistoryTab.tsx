import useMediaQuery from '@mui/material/useMediaQuery'
import { Typography } from '@tessera-ts/assets'
import { EmptyState, HistoryTable, TemplateIcon, type HistoryTableValueStyle } from '@tessera-ts/templates'
import { useGet } from '../../api/client'
import type { ChampionshipHistory, Scoring } from '../../api/types'
import { Async } from '../../components/Async'
import { PlayerButton } from '../../components/PlayerProfile'
import { Section } from '../../components/Section'
import { outcomeColor } from '../../theme/tessera'
import type { ChampionshipTabProps } from './ChampionshipPage'
import { useSeasonFilter } from './useSeasonFilter'

/** Cor e legenda de cada pontuação. A regra é do campeonato, então resultados diferentes podem valer o mesmo. */
function valueStyles(scoring: Scoring, allowsDraw: boolean) {
  const results = [
    { points: scoring.win, label: 'vitória', style: outcomeColor.win },
    { points: scoring.tieBreakWin, label: 'vitória no último set', style: outcomeColor.win },
    { points: allowsDraw ? scoring.draw : null, label: 'empate', style: outcomeColor.draw },
    { points: scoring.tieBreakLoss, label: 'derrota no último set', style: outcomeColor.loss },
    { points: scoring.loss, label: 'derrota', style: outcomeColor.loss },
  ]
  const styles: Record<string, HistoryTableValueStyle> = {}
  for (const { points, label, style } of results) {
    if (points === null) continue
    const same = styles[points]
    styles[points] = same ? { ...same, label: `${same.label} ou ${label}` } : { ...style, label }
  }
  return styles
}

/** Pontos de cada pessoa em cada jogo, na ordem da classificação. */
export function HistoryTab({ championship }: ChampionshipTabProps) {
  const { search, seasonId, filter } = useSeasonFilter(championship)
  const scope = { clubId: championship.clubId, championshipId: championship.id, seasonId }
  // No celular, os pontos vão embaixo do nome: duas colunas fixas não deixariam espaço para os dias.
  const isNarrow = useMediaQuery('(max-width: 599px)')
  const query = useGet<ChampionshipHistory>(`/api/championships/${championship.id}/history${search}`)

  return (
    <Section title="Histórico" icon="table" description="Pontos de cada jogador em cada jogo. Clique no dia para ver a escalação ou no nome para ver a ficha." actions={filter}>
      <Async query={query}>
        {({ games, rows }) => games.length === 0 ? <EmptyState icon={<TemplateIcon name="calendar" size="inherit" />} message="Nenhum jogo encerrado nesta temporada." /> : (
          <HistoryTable
            caption="Pontos de cada jogador por jogo"
            dates={games.map(({ id, date }) => ({ id, date, href: `/jogos/${id}` }))}
            rows={rows.map(({ person, points, results }) => ({ id: person.id, name: <PlayerButton scope={scope} person={person}><span>{person.name}{isNarrow && <><br /><Typography component="span" fontSize={12} textColor="text.secondary">{points} pts</Typography></>}</span></PlayerButton>, values: results, total: points }))}
            {...(isNarrow && { totalHeader: false, nameWidth: 100 })}
            values={valueStyles(championship.settings.scoring, championship.allowsDraw)}
          />
        )}
      </Async>
    </Section>
  )
}
