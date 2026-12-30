import { useParams } from 'react-router'
import { useGet } from '../../api/client'
import type { ChampionshipDetails } from '../../api/types'
import { Async } from '../../components/Async'
import { Page, PageTabs } from '../../components/Page'
import { dayLabel, modalityLabel } from '../../lib/labels'
import { hasPlayerStats } from '../../lib/stats'
import { AwardsTab } from './AwardsTab'
import { GamesTab } from './GamesTab'
import { HistoryTab } from './HistoryTab'
import { PairsTab } from './PairsTab'
import { RankingTab } from './RankingTab'
import { SettingsTab } from './SettingsTab'
import { StatsTab } from './StatsTab'

export interface ChampionshipTabProps { championship: ChampionshipDetails }

export function ChampionshipPage() {
  const { id } = useParams()
  const query = useGet<ChampionshipDetails>(`/api/championships/${id}`)
  const data = query.data
  return (
    <Page
      clubId={data?.clubId}
      icon="trophy"
      subtitle={data && [
        modalityLabel[data.settings.modality],
        [dayLabel[data.settings.matchDay], data.settings.startTime?.slice(0, 5)].filter(Boolean).join(', '),
        data.settings.location,
      ].filter(Boolean).join(' · ')}
      title={data?.settings.name ?? 'Campeonato'}
      breadcrumbs={data && [{ label: 'Clubes', href: '/clubes' }, { label: data.clubName, href: `/clubes/${data.clubId}` }, { label: data.settings.name }]}
    >
      <Async query={query}>
        {(championship) => (
          <PageTabs
            label="Seções do campeonato"
            tabs={[
              { value: 'classificacao', label: 'Classificação', content: <RankingTab championship={championship} /> },
              { value: 'jogos', label: 'Jogos', content: <GamesTab championship={championship} /> },
              { value: 'historico', label: 'Histórico', content: <HistoryTab championship={championship} /> },
              ...(hasPlayerStats(championship.settings.modality) ? [{ value: 'estatisticas', label: 'Estatísticas', content: <StatsTab championship={championship} /> }] : []),
              { value: 'craques', label: 'Craques e perebas', content: <AwardsTab championship={championship} /> },
              { value: 'duplas', label: 'Duplas e rodízio', content: <PairsTab championship={championship} /> },
              { value: 'configuracao', label: 'Configuração', content: <SettingsTab championship={championship} /> },
            ]}
          />
        )}
      </Async>
    </Page>
  )
}
