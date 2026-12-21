import { Button, Chip, Typography } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { ChampionshipSummary, CreatedId, TournamentSummary } from '../../api/types'
import { Async } from '../../components/Async'
import { CardGrid, Columns, LinkCard, Section } from '../../components/Section'
import { formatLabel, modalityLabel, tournamentStatusLabel } from '../../lib/labels'
import { ChampionshipForm } from '../championship/ChampionshipForm'
import { TournamentForm } from '../tournament/TournamentForm'
import type { ClubTabProps } from './ClubPage'

export function CompetitionsTab({ club, isBoard }: ClubTabProps) {
  const navigate = useNavigate()
  const individual = useGet<ChampionshipSummary[]>(`/api/clubs/${club.id}/championships`)
  const byTeam = useGet<TournamentSummary[]>(`/api/clubs/${club.id}/tournaments`)
  const { run, pending } = useAction()
  const [creating, setCreating] = useState<'individual' | 'team' | null>(null)
  const form = { pending, title: 'Criar campeonato', submitLabel: 'Criar campeonato', onClose: () => setCreating(null) }

  return (
    <>
      <Columns>
      <Section
        title="Individuais"
        icon="person"
        description="Os times são misturados a cada jogo e os pontos são de cada jogador."
        actions={isBoard && <Button onClick={() => setCreating('individual')}>Criar individual</Button>}
      >
        <Async query={individual}>
          {(list) => list.length === 0 ? <EmptyState icon={<TemplateIcon name="trophy" size="inherit" />} message="Nenhum campeonato individual" description={isBoard ? 'Crie o primeiro e monte o elenco.' : 'A diretoria do clube ainda não criou nenhum.'} /> : (
            <CardGrid>
              {list.map((item) => (
                <LinkCard key={item.id} href={`/campeonatos/${item.id}`} icon="trophy" title={item.name} subtitle={`${modalityLabel[item.modality]} · ${item.rosterCount} no elenco`} />
              ))}
            </CardGrid>
          )}
        </Async>
      </Section>
      <Section
        title="Por equipe"
        icon="groups"
        description="Equipes fixas, do clube ou de clubes convidados, com tabela de jogos."
        actions={isBoard && <Button onClick={() => setCreating('team')}>Criar por equipe</Button>}
      >
        <Async query={byTeam}>
          {(list) => list.length === 0 ? <EmptyState icon={<TemplateIcon name="trophy" size="inherit" />} message="Nenhum campeonato por equipe" description={isBoard ? 'Crie um e convide outros clubes.' : 'A diretoria do clube ainda não criou nenhum.'} /> : (
            <CardGrid>
              {list.map((item) => (
                <LinkCard key={item.id} href={`/torneios/${item.id}`} icon="trophy" title={item.name} subtitle={`Organizado por ${item.organizerName}`}>
                  <Chip label={item.myClubStatus === 'Pending' ? 'Convite para responder' : tournamentStatusLabel[item.status]} color={item.myClubStatus === 'Pending' ? 'warning' : item.status === 'Finished' ? 'neutral' : 'success'} />
                  <Typography fontSize={14} textColor="text.secondary">{modalityLabel[item.modality]} · {formatLabel[item.format]}</Typography>
                </LinkCard>
              ))}
            </CardGrid>
          )}
        </Async>
      </Section>
      </Columns>
      {creating === 'individual' && (
        <ChampionshipForm {...form} modalities={club.profile.modalities} onCreate={(body) => void run(async () => {
          const { id } = await api.post<CreatedId>(`/api/clubs/${club.id}/championships`, body)
          navigate(`/campeonatos/${id}?aba=elenco`)
        }, 'Campeonato criado. Agora monte o elenco.')} />
      )}
      {creating === 'team' && (
        <TournamentForm {...form} modalities={club.profile.modalities} onSubmit={(body) => void run(async () => {
          const { id } = await api.post<CreatedId>(`/api/clubs/${club.id}/tournaments`, body)
          navigate(`/torneios/${id}`)
        }, 'Campeonato criado. Agora inscreva as equipes.')} />
      )}
    </>
  )
}
