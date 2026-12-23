import Box from '@mui/material/Box'
import { Chip, SearchField, Typography } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { CreatedId, TournamentSummary } from '../../api/types'
import { Async } from '../../components/Async'
import { Page } from '../../components/Page'
import { HeroButton } from '../../components/PageHero'
import { CardGrid, Columns, LinkCard, Section } from '../../components/Section'
import { competitorLabel, countOf, formatLabel, sportName, tournamentKindLabel, tournamentRoleLabel, tournamentStatusLabel } from '../../lib/labels'
import { TournamentForm } from './TournamentForm'

/** Campeonatos abertos: os meus e os públicos. Os internos ficam na aba do clube. */
export function TournamentsPage() {
  const navigate = useNavigate()
  const { run, pending } = useAction()
  const [creating, setCreating] = useState(false)
  const [search, setSearch] = useState('')
  const [text, setText] = useState('')
  const mine = useGet<TournamentSummary[]>('/api/tournaments')
  const found = useGet<TournamentSummary[]>(`/api/tournaments/public${text ? `?text=${encodeURIComponent(text)}` : ''}`)

  return (
    <Page title="Campeonatos" icon="trophy" subtitle="Crie o seu ou entre em um que já existe. Não precisa ter clube." actions={<HeroButton onClick={() => setCreating(true)}>Criar campeonato</HeroButton>}>
      <Columns>
        <Section title="Meus campeonatos" icon="trophy" description="Os que você organiza, disputa ou foi convidado.">
          <Async query={mine}>
            {(list) => list.length === 0
              ? <EmptyState icon={<TemplateIcon name="trophy" size="inherit" />} message="Você ainda não está em nenhum campeonato" description="Crie um ou procure entre os públicos." />
              : <Cards list={list} />}
          </Async>
        </Section>
        <Section title="Encontrar campeonatos" icon="search" description="Os públicos, dos mais novos para os mais antigos.">
          {/* O navegador põe outro "x" nos campos de busca; fica só o do Tessera. */}
          <Box sx={{ mb: 2, '& input::-webkit-search-cancel-button': { display: 'none' } }}>
            <SearchField
              label="Nome ou esporte" placeholder="Nome ou esporte" fullWidth width="100%" value={search} onSearch={(value) => setText(value.trim())} clearable clearLabel="Limpar busca" helperText="Aperte Enter para procurar."
              onChange={(value) => { setSearch(value); if (!value) setText('') }}
            />
          </Box>
          <Async query={found}>
            {(list) => list.length === 0
              ? <EmptyState icon={<TemplateIcon name="search" size="inherit" />} message={text ? 'Nenhum campeonato encontrado' : 'Nenhum campeonato público para entrar'} description={text ? `Não há campeonato público com “${text}” no nome ou no esporte.` : undefined} />
              : <Cards list={list} />}
          </Async>
        </Section>
      </Columns>
      {creating && (
        <TournamentForm
          title="Criar campeonato" submitLabel="Criar campeonato" isInternal={false} pending={pending} onClose={() => setCreating(false)}
          onSubmit={(body) => void run(async () => {
            const { id } = await api.post<CreatedId>('/api/tournaments', body)
            navigate(`/torneios/${id}`)
          }, 'Campeonato criado. Agora chame os organizadores e os participantes.')}
        />
      )}
    </Page>
  )
}

function Cards({ list }: { list: TournamentSummary[] }) {
  return (
    <CardGrid>
      {list.map((item) => (
        <LinkCard key={item.id} href={`/torneios/${item.id}`} icon="trophy" title={item.name} subtitle={[sportName(item), tournamentKindLabel[item.kind], formatLabel[item.format]].join(' · ')}>
          {item.myRole !== 'None' && <Chip label={tournamentRoleLabel[item.myRole]} color={item.myRole === 'Invited' ? 'warning' : item.myRole === 'Requested' ? 'info' : 'success'} />}
          <Chip label={tournamentStatusLabel[item.status]} color="neutral" />
          {!item.isPublic && <Chip label="Privado" color="neutral" />}
          <Typography fontSize={14} textColor="text.secondary">{countOf(item.competitors, competitorLabel[item.kind])}</Typography>
        </LinkCard>
      ))}
    </CardGrid>
  )
}
