import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Alert, Button, Table, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { TournamentDetails } from '../../api/types'
import { Async } from '../../components/Async'
import { FormDrawer } from '../../components/SideDrawer'
import { Page, PageTabs } from '../../components/Page'
import { HeroChip } from '../../components/PageHero'
import { PeriodFields, toPeriod, type PeriodDraft } from '../../components/PeriodFields'
import { Columns, Section, Toolbar } from '../../components/Section'
import { StatsTable } from '../../components/StatsTable'
import { formatDate, formatSigned, parseDate } from '../../lib/format'
import { competitorLabel, countOf, formatLabel, groupName, sportName, tournamentKindLabel, tournamentStatusLabel } from '../../lib/labels'
import { hasPlayerStats, sumStats } from '../../lib/stats'
import { EntrantMark } from './EntrantMark'
import { Fixtures } from './Fixtures'
import { MyEntry, Participants } from './Participants'
import { TournamentForm } from './TournamentForm'

interface Props { tournament: TournamentDetails }

export function TournamentPage() {
  const { id } = useParams()
  const query = useGet<TournamentDetails>(`/api/tournaments/${id}`)
  const data = query.data
  const name = data?.settings.name ?? 'Campeonato'
  return (
    <Page
      clubId={data && (data.club?.id ?? null)}
      title={name}
      icon="trophy"
      subtitle={data && [
        sportName(data.settings), tournamentKindLabel[data.settings.kind], formatLabel[data.settings.format], `${formatDate(data.settings.startsOn)} a ${formatDate(data.settings.endsOn)}`,
      ].join(' · ')}
      badges={data && (
        <>
          <HeroChip label={tournamentStatusLabel[data.status]} />
          {!data.club && <HeroChip label={data.settings.isPublic ? 'Público' : 'Privado'} />}
        </>
      )}
      breadcrumbs={data?.club
        ? [{ label: 'Clubes', href: '/clubes' }, { label: data.club.name, href: `/clubes/${data.club.id}?aba=campeonatos` }, { label: name }]
        : [{ label: 'Campeonatos', href: '/torneios' }, { label: name }]}
    >
      <Async query={query}>{(tournament) => <Content tournament={tournament} />}</Async>
    </Page>
  )
}

function Content({ tournament }: Props) {
  const navigate = useNavigate()
  const { run, pending } = useAction()
  const [dialog, setDialog] = useState<'edit' | 'dates' | 'start' | 'delete' | null>(null)
  const { settings, status, isOrganizer, club } = tournament
  const url = `/api/tournaments/${tournament.id}`
  const champion = tournament.entrants.find((e) => e.id === tournament.championId)
  const accepted = tournament.entrants.filter((e) => e.status === 'Accepted').length
  const unanswered = tournament.entrants.length - accepted
  const groupsFinished = settings.format === 'GroupsAndKnockout' && status === 'Rounds' && tournament.fixtures.every((f) => f.homeScore !== null)
  const close = () => setDialog(null)

  const participants = { value: 'participantes', label: 'Participantes', content: <Participants tournament={tournament} /> }
  const games = { value: 'jogos', label: 'Jogos', content: <Fixtures tournament={tournament} /> }
  const standings = { value: 'classificacao', label: 'Classificação', content: <Standings tournament={tournament} /> }

  const statistics = { value: 'estatisticas', label: 'Estatísticas', content: <Statistics tournament={tournament} /> }
  const hasStats = hasPlayerStats(settings.modality) && tournament.entrants.some((e) => e.players.length > 0)

  return (
    <>
      {isOrganizer && <Toolbar>
        {status === 'Registration' && (
          <>
            <Button disabled={accepted < 2} onClick={() => setDialog('start')}>Sortear e começar</Button>
            <Button variant="outlined" onClick={() => setDialog('edit')}>Editar</Button>
          </>
        )}
        {status !== 'Registration' && <Button variant="outlined" onClick={() => setDialog('dates')}>Editar datas</Button>}
        {groupsFinished && <Button disabled={pending} onClick={() => void run(() => api.post(`${url}/knockout`), 'Mata-mata montado.')}>Montar o mata-mata</Button>}
        {tournament.canDelete && <Button variant="text" textColor="error.main" onClick={() => setDialog('delete')}>Excluir</Button>}
      </Toolbar>}
      {champion && <Box sx={{ mb: 2.5 }}><Alert severity="success" title="Campeão">{champion.name}</Alert></Box>}
      {status === 'Registration' && !club && <MyEntry tournament={tournament} />}
      {status === 'Registration' ? participants.content : (
        <PageTabs label="Seções do campeonato" tabs={[games, ...(tournament.standings.length > 0 ? [standings] : []), ...(hasStats ? [statistics] : []), participants]} />
      )}
      {dialog === 'edit' && <TournamentForm title="Editar campeonato" submitLabel="Salvar" initial={settings} isInternal={club !== null} pending={pending} onClose={close} onSubmit={(body) => void run(() => api.put(url, body), 'Campeonato salvo.').then((ok) => ok && close())} />}
      {dialog === 'dates' && <DatesForm tournament={tournament} onClose={close} />}
      {dialog === 'start' && (
        <FormDrawer title="Sortear e começar" submitLabel="Sortear e começar" pending={pending} onClose={close} onSubmit={() => void run(() => api.post(`${url}/start`), 'Jogos sorteados.').then((ok) => ok && close())}>
          <Typography>As inscrições se encerram com {countOf(accepted, competitorLabel[settings.kind])}, e o sistema sorteia os confrontos. Não dá para desfazer.</Typography>
          {unanswered > 0 && <Alert severity="warning">{unanswered === 1 ? 'Há 1 pedido ou convite sem resposta, que fica de fora.' : `Há ${unanswered} pedidos ou convites sem resposta, que ficam de fora.`}</Alert>}
        </FormDrawer>
      )}
      {dialog === 'delete' && (
        <FormDrawer
          title="Excluir campeonato" submitLabel="Excluir" danger pending={pending} onClose={close}
          onSubmit={() => void run(async () => {
            await api.delete(url)
            navigate(club ? `/clubes/${club.id}?aba=campeonatos` : '/torneios')
          }, 'Campeonato excluído.')}
        >
          <Typography>O campeonato "{settings.name}" vai sumir com os participantes, os jogos e os placares. Não dá para desfazer.</Typography>
        </FormDrawer>
      )}
    </>
  )
}

function DatesForm({ tournament, onClose }: Props & { onClose: () => void }) {
  const { run, pending } = useAction()
  const [dates, setDates] = useState<PeriodDraft>({ startsOn: parseDate(tournament.settings.startsOn), endsOn: parseDate(tournament.settings.endsOn) })
  const period = toPeriod(dates)
  return (
    <FormDrawer title="Editar datas" submitLabel="Salvar" pending={pending} disabled={!period} onClose={onClose} onSubmit={() => void run(() => api.put(`/api/tournaments/${tournament.id}/period`, period), 'Datas salvas.').then((ok) => ok && onClose())}>
      <PeriodFields value={dates} onChange={setDates} />
    </FormDrawer>
  )
}

/** Artilheiros, assistências e cartões, somados dos jogos. */
function Statistics({ tournament }: Props) {
  const totals = sumStats(tournament.fixtures.flatMap((f) => f.stats))
  const lines = tournament.entrants
    .flatMap((team) => team.players.map((player) => ({ id: player.id, name: player.name, team: team.name, counts: totals.get(player.id) })))
    .flatMap(({ counts, ...player }) => (counts ? [{ ...player, ...counts }] : []))
    .sort((a, b) => b.goals - a.goals || b.assists - a.assists || a.name.localeCompare(b.name))
  return (
    <Section title="Gols, assistências e cartões" icon="star" description="Primeiro os artilheiros. Clique no título de uma coluna para ordenar por ela.">
      <StatsTable lines={lines} />
    </Section>
  )
}

function Standings({ tournament }: Props) {
  const entrants = new Map(tournament.entrants.map((e) => [e.id, e]))
  const number = (id: 'points' | 'games' | 'wins' | 'draws' | 'losses' | 'scoreFor' | 'scoreAgainst', header: string) => ({ id, header, field: id, align: 'right' as const })
  return <Columns>{tournament.standings.map(({ group, lines }) => (
    <Section key={group ?? 0} icon="trophy" title={group ? groupName(group) : 'Classificação'} description={group ? `${tournament.settings.qualifiersPerGroup} se classificam.` : undefined}>
      <Table
        aria-label={group ? `Classificação do ${groupName(group)}` : 'Classificação'}
        rows={lines}
        getRowId={(line) => line.entrantId}
        rowColor={(line) => (group && line.place <= tournament.settings.qualifiersPerGroup ? 'success' : undefined)}
        columns={[
          { id: 'place', header: '#', field: 'place', align: 'right' },
          { id: 'entrant', header: { Teams: 'Equipe', Individual: 'Competidor', Clubs: 'Clube' }[tournament.settings.kind], rowHeader: true, minWidth: 140, render: (line) => <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}><EntrantMark entrant={entrants.get(line.entrantId)!} /><span>{entrants.get(line.entrantId)!.name}</span></Stack> },
          { ...number('points', 'P'), cellStyle: { fontWeight: 700 } },
          number('games', 'J'),
          number('wins', 'V'),
          ...(tournament.settings.allowsDraw ? [number('draws', 'E')] : []),
          number('losses', 'D'),
          number('scoreFor', 'Pró'),
          number('scoreAgainst', 'Contra'),
          { id: 'difference', header: 'Saldo', align: 'right', render: (line) => formatSigned(line.difference) },
        ]}
      />
    </Section>
  ))}</Columns>
}
