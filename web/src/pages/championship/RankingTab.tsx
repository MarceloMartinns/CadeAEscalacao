import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Chip, Typography } from '@tessera-ts/assets'
import { DataTable } from '@tessera-ts/templates'
import { useGet } from '../../api/client'
import type { RankingRow } from '../../api/types'
import { Async } from '../../components/Async'
import { PlayerButton } from '../../components/PlayerProfile'
import { Section } from '../../components/Section'
import { formatDate, formatPercent, formatSigned } from '../../lib/format'
import { describeRanking, rankingOf } from '../../lib/ranking'
import type { ChampionshipTabProps } from './ChampionshipPage'
import { Podium } from './Podium'
import { RecentResults, RecentResultsLegend } from './RecentResults'
import { useSeasonFilter } from './useSeasonFilter'

export function RankingTab({ championship }: ChampionshipTabProps) {
  const { search, seasonId, filter } = useSeasonFilter(championship)
  const scope = { clubId: championship.clubId, championshipId: championship.id, seasonId }
  const query = useGet<RankingRow[]>(`/api/championships/${championship.id}/ranking${search}`)
  const number = (id: keyof RankingRow & string, header: string) => ({ id, header, align: 'right' as const, width: 72, searchable: false, value: (row: RankingRow) => row[id] as number, field: id })

  return (
    <Section
      title="Classificação"
      icon="trophy"
      description={`Critérios, em ordem: ${describeRanking(rankingOf(championship.seasons, seasonId), championship.settings.modality)}. Quem empata em todos divide a posição. Clique em um nome para ver a ficha.`}
      actions={filter}
    >
      <Async query={query}>
        {(rows) => (
          <Box sx={{ display: 'grid', gap: 2.5, gridTemplateColumns: 'minmax(0, 1fr)' }}>
            <Podium rows={rows} scope={scope} />
            <Box>
              <DataTable
                rows={rows}
                getRowId={(row) => row.person.id}
                aria-label="Classificação"
                search={rows.length > 8 ? { label: 'Buscar jogador' } : false}
                icon={false}
                pagination={false}
                table={{ rowStyle: (row) => (row.person.id === championship.myId ? { backgroundColor: 'rgba(22, 101, 52, .1)' } : undefined) }}
                emptyState={{ message: 'Nenhum jogo encerrado nesta temporada.', icon: 'file' }}
                columns={[
                  number('place', '#'),
                  {
                    id: 'nome', header: 'Jogador', rowHeader: true, minWidth: 150, value: (row) => row.person.name,
                    render: (row) => (
                      <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                        <PlayerButton scope={scope} person={row.person}><Typography component="span" fontWeight={600} fontSize={14}>{row.person.name}</Typography></PlayerButton>
                        {row.isSubstitute && <Chip label="suplente" color="neutral" />}
                      </Stack>
                    ),
                  },
                  { ...number('points', 'P'), cellStyle: { fontWeight: 700 } },
                  number('games', 'J'),
                  number('wins', 'V'),
                  ...(championship.allowsDraw ? [number('draws', 'E')] : []),
                  number('losses', 'D'),
                  { ...number('difference', 'Saldo'), width: 90, render: (row) => formatSigned(row.difference) },
                  { ...number('performance', 'Aprov.'), width: 96, render: (row) => formatPercent(row.performance) },
                  { id: 'lastWin', header: 'Última vitória', align: 'right', width: 130, searchable: false, value: (row) => row.lastWin ?? '', render: (row) => (row.lastWin ? formatDate(row.lastWin) : '–') },
                  { id: 'recentResults', header: 'Últimos 5', align: 'right', width: 150, searchable: false, sortable: false, render: (row) => <RecentResults results={row.recentResults} /> },
                ]}
              />
              {rows.length > 0 && <RecentResultsLegend allowsDraw={championship.allowsDraw} />}
            </Box>
          </Box>
        )}
      </Async>
    </Section>
  )
}
