import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Alert, Button, Chip, NumberField, Select, Table, TextField, Typography } from '@tessera-ts/assets'
import { EmptyState } from '@tessera-ts/templates'
import { useState } from 'react'
import { useParams } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { ClubSummary, Fixture, Team, TournamentDetails } from '../../api/types'
import { Async } from '../../components/Async'
import { FormModal } from '../../components/FormModal'
import { Page, PageTabs } from '../../components/Page'
import { PeriodFields, toPeriod, type PeriodDraft } from '../../components/PeriodFields'
import { Columns, Row, Rows, Section, Toolbar } from '../../components/Section'
import { formatDate, formatDateTime, formatSigned, parseDate } from '../../lib/format'
import { formatLabel, invitationLabel, modalityLabel, scoreUnit, tournamentStatusLabel } from '../../lib/labels'
import { green } from '../../theme/tessera'
import { TeamColor } from '../club/TeamsTab'
import { TournamentForm } from './TournamentForm'

interface Props { tournament: TournamentDetails }

const groupName = (group: number) => `Grupo ${String.fromCharCode(64 + group)}`

export function TournamentPage() {
  const { id } = useParams()
  const query = useGet<TournamentDetails>(`/api/tournaments/${id}`)
  const data = query.data
  return (
    <Page
      clubId={data?.organizerClubId}
      title={data?.settings.name ?? 'Campeonato'}
      icon="trophy"
      subtitle={data && `${modalityLabel[data.settings.modality]} · ${formatLabel[data.settings.format]} · ${formatDate(data.settings.startsOn)} a ${formatDate(data.settings.endsOn)}`}
      badges={data && <Chip label={tournamentStatusLabel[data.status]} backgroundColor="#FFFFFF" textColor={green.dark} />}
      breadcrumbs={[{ label: 'Clubes', href: '/clubes' }, { label: data?.settings.name ?? 'Campeonato' }]}
    >
      <Async query={query}>{(tournament) => <Content tournament={tournament} />}</Async>
    </Page>
  )
}

function Content({ tournament }: Props) {
  const { run, pending } = useAction()
  const [dialog, setDialog] = useState<'edit' | 'dates' | 'start' | null>(null)
  const { settings, status, isOrganizer } = tournament
  const url = `/api/tournaments/${tournament.id}`
  const champion = tournament.teams.find((t) => t.id === tournament.championTeamId)
  const pendingInvitations = tournament.clubs.filter((c) => c.status === 'Pending' && c.isMyBoard)
  const groupsFinished = settings.format === 'GroupsAndKnockout' && status === 'Rounds' && tournament.fixtures.every((f) => f.homeScore !== null)
  const close = () => setDialog(null)

  const participants = { value: 'participantes', label: 'Participantes', content: <Participants tournament={tournament} /> }
  const games = { value: 'jogos', label: 'Jogos', content: <Fixtures tournament={tournament} /> }
  const standings = { value: 'classificacao', label: 'Classificação', content: <Standings tournament={tournament} /> }

  return (
    <>
      {isOrganizer && <Toolbar>
        {status === 'Registration' && (
          <>
            <Button disabled={tournament.teams.length < 2} onClick={() => setDialog('start')}>Sortear e começar</Button>
            <Button variant="outlined" onClick={() => setDialog('edit')}>Editar</Button>
          </>
        )}
        {status !== 'Registration' && <Button variant="outlined" onClick={() => setDialog('dates')}>Editar datas</Button>}
        {groupsFinished && <Button disabled={pending} onClick={() => void run(() => api.post(`${url}/knockout`), 'Mata-mata montado.')}>Montar o mata-mata</Button>}
      </Toolbar>}
      {(champion || pendingInvitations.length > 0) && <Stack spacing={1} sx={{ mb: 2.5 }}>
        {champion && <Alert severity="success" title="Campeão">{champion.name}</Alert>}
        {pendingInvitations.map((club) => (
          <Alert key={club.clubId} severity="info" title={`${club.name} foi convidado`} action={(
            <Stack direction="row" spacing={1}>
              <Button size="small" disabled={pending} onClick={() => void run(() => api.post(`${url}/clubs/${club.clubId}/answer`, { accept: true }), 'Convite aceito. Inscreva suas equipes.')}>Aceitar</Button>
              <Button size="small" variant="outlined" disabled={pending} onClick={() => void run(() => api.post(`${url}/clubs/${club.clubId}/answer`, { accept: false }), 'Convite recusado.')}>Recusar</Button>
            </Stack>
          )}>
            Aceite para inscrever equipes neste campeonato.
          </Alert>
        ))}
      </Stack>}
      {status === 'Registration' ? participants.content : (
        <PageTabs label="Seções do campeonato" tabs={[games, ...(tournament.standings.length > 0 ? [standings] : []), participants]} />
      )}
      {dialog === 'edit' && <TournamentForm title="Editar campeonato" submitLabel="Salvar" initial={settings} pending={pending} onClose={close} onSubmit={(body) => void run(() => api.put(url, body), 'Campeonato salvo.').then((ok) => ok && close())} />}
      {dialog === 'dates' && <DatesForm tournament={tournament} onClose={close} />}
      {dialog === 'start' && (
        <FormModal title="Sortear e começar" submitLabel="Sortear e começar" pending={pending} onClose={close} onSubmit={() => void run(() => api.post(`${url}/start`), 'Jogos sorteados.').then((ok) => ok && close())}>
          <Typography>As inscrições se encerram com {tournament.teams.length} equipes, e o sistema sorteia os confrontos. Não dá para desfazer.</Typography>
        </FormModal>
      )}
    </>
  )
}

function DatesForm({ tournament, onClose }: Props & { onClose: () => void }) {
  const { run, pending } = useAction()
  const [dates, setDates] = useState<PeriodDraft>({ startsOn: parseDate(tournament.settings.startsOn), endsOn: parseDate(tournament.settings.endsOn) })
  const period = toPeriod(dates)
  return (
    <FormModal title="Editar datas" submitLabel="Salvar" pending={pending} disabled={!period} onClose={onClose} onSubmit={() => void run(() => api.put(`/api/tournaments/${tournament.id}/period`, period), 'Datas salvas.').then((ok) => ok && onClose())}>
      <PeriodFields value={dates} onChange={setDates} />
    </FormModal>
  )
}

function Participants({ tournament }: Props) {
  const { run, pending } = useAction()
  const [inviting, setInviting] = useState(false)
  const [search, setSearch] = useState('')
  const [clubId, setClubId] = useState<string | null>(null)
  const found = useGet<ClubSummary[]>(inviting && search.trim().length >= 2 ? `/api/clubs/search?text=${encodeURIComponent(search.trim())}` : null).data ?? []
  const isOpen = tournament.status === 'Registration'
  const url = `/api/tournaments/${tournament.id}`
  return (
    <>
      <Columns>
      <Section title="Clubes" icon="groups" actions={isOpen && tournament.isOrganizer && <Button variant="outlined" onClick={() => setInviting(true)}>Convidar clube</Button>}>
        <Rows label="Clubes">
          {tournament.clubs.map((club) => (
            <Row key={club.clubId} person={club.name} end={isOpen && club.status === 'Accepted' && club.isMyBoard && <RegisterTeam tournament={tournament} clubId={club.clubId} />}>
              <Typography fontWeight={600}>{club.name}</Typography>
              <Chip label={club.clubId === tournament.organizerClubId ? 'Organizador' : invitationLabel[club.status]} color={club.status === 'Accepted' ? 'success' : 'neutral'} />
            </Row>
          ))}
        </Rows>
      </Section>
      <Section icon="groups" title={`Equipes (${tournament.teams.length})`}>
        {tournament.teams.length === 0 ? <EmptyState icon="person" message="Nenhuma equipe inscrita." /> : (
          <Rows label="Equipes">
            {tournament.teams.map((team) => {
              const canRemove = isOpen && (tournament.isOrganizer || tournament.clubs.some((c) => c.clubId === team.clubId && c.isMyBoard))
              return (
                <Row key={team.id} end={canRemove && <Button size="small" variant="text" textColor="error.main" disabled={pending} aria-label={`Retirar ${team.name}`} onClick={() => void run(() => api.delete(`${url}/teams/${team.id}`), 'Equipe retirada.')}>Retirar</Button>}>
                  <TeamColor color={team.color} />
                  <Typography fontWeight={600}>{team.name}</Typography>
                  <Typography fontSize={14} textColor="text.secondary">{team.clubName}</Typography>
                </Row>
              )
            })}
          </Rows>
        )}
      </Section>
      </Columns>
      {inviting && (
        <FormModal title="Convidar clube" submitLabel="Convidar" pending={pending} disabled={!clubId} onClose={() => setInviting(false)} onSubmit={() => void run(() => api.post(`${url}/clubs`, { clubId }), 'Convite enviado.').then((ok) => ok && setInviting(false))}>
          <TextField label="Procurar clube" autoFocus value={search} onChange={setSearch} helperText="Digite pelo menos 2 letras." />
          <Select label="Clube" value={clubId} onChange={setClubId} noOptionsText="Nenhum clube encontrado" options={found.filter((c) => !tournament.clubs.some((x) => x.clubId === c.id && x.status !== 'Declined')).map((c) => ({ value: c.id, label: c.name }))} />
        </FormModal>
      )}
    </>
  )
}

function RegisterTeam({ tournament, clubId }: Props & { clubId: string }) {
  const { run, pending } = useAction()
  const [open, setOpen] = useState(false)
  const [teamId, setTeamId] = useState<string | null>(null)
  const teams = (useGet<Team[]>(`/api/clubs/${clubId}/teams`).data ?? []).filter((t) => t.modality === tournament.settings.modality && !tournament.teams.some((x) => x.id === t.id))
  return (
    <>
      <Button size="small" onClick={() => { setTeamId(null); setOpen(true) }}>Inscrever equipe</Button>
      {open && (
        <FormModal title="Inscrever equipe" submitLabel="Inscrever" pending={pending} disabled={!teamId} onClose={() => setOpen(false)} onSubmit={() => void run(() => api.post(`/api/tournaments/${tournament.id}/teams`, { teamId }), 'Equipe inscrita.').then((ok) => ok && setOpen(false))}>
          <Select label="Equipe" value={teamId} onChange={setTeamId} options={teams.map((t) => ({ value: t.id, label: t.name }))} noOptionsText={`Nenhuma equipe de ${modalityLabel[tournament.settings.modality]} para inscrever`} helperText="Crie equipes na aba Equipes do clube." />
        </FormModal>
      )}
    </>
  )
}

function Standings({ tournament }: Props) {
  const teams = new Map(tournament.teams.map((t) => [t.id, t]))
  const number = (id: 'points' | 'games' | 'wins' | 'draws' | 'losses' | 'scoreFor' | 'scoreAgainst', header: string) => ({ id, header, field: id, align: 'right' as const })
  return <Columns>{tournament.standings.map(({ group, lines }) => (
    <Section key={group ?? 0} icon="trophy" title={group ? groupName(group) : 'Classificação'} description={group ? `${tournament.settings.qualifiersPerGroup} se classificam.` : undefined}>
      <Table
        aria-label={group ? `Classificação do ${groupName(group)}` : 'Classificação'}
        rows={lines}
        getRowId={(line) => line.teamId}
        rowColor={(line) => (group && line.place <= tournament.settings.qualifiersPerGroup ? 'success' : undefined)}
        columns={[
          { id: 'place', header: '#', field: 'place', align: 'right' },
          { id: 'team', header: 'Equipe', rowHeader: true, minWidth: 140, render: (line) => <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}><TeamColor color={teams.get(line.teamId)!.color} /><span>{teams.get(line.teamId)!.name}</span></Stack> },
          { ...number('points', 'P'), cellStyle: { fontWeight: 700 } },
          number('games', 'J'),
          number('wins', 'V'),
          ...(tournament.allowsDraw ? [number('draws', 'E')] : []),
          number('losses', 'D'),
          number('scoreFor', 'Pró'),
          number('scoreAgainst', 'Contra'),
          { id: 'difference', header: 'Saldo', align: 'right', render: (line) => formatSigned(line.difference) },
        ]}
      />
    </Section>
  ))}</Columns>
}

/** "Final", "Semifinal"... conforme quantas fases faltam. */
function knockoutRoundName(round: number, rounds: number) {
  return ['Final', 'Semifinal', 'Quartas de final', 'Oitavas de final'][rounds - round] ?? `Fase ${round}`
}

function Fixtures({ tournament }: Props) {
  const { run, pending } = useAction()
  const [editing, setEditing] = useState<{ fixture: Fixture; kind: 'result' | 'schedule' } | null>(null)
  const [home, setHome] = useState<number | null>(null)
  const [away, setAway] = useState<number | null>(null)
  const [homePenalties, setHomePenalties] = useState<number | null>(null)
  const [awayPenalties, setAwayPenalties] = useState<number | null>(null)
  const [playsAt, setPlaysAt] = useState('')
  const teams = new Map(tournament.teams.map((t) => [t.id, t]))
  const unit = scoreUnit[tournament.settings.modality]
  const knockoutRounds = Math.max(0, ...tournament.fixtures.filter((f) => f.isKnockout).map((f) => f.round))
  const hasKnockout = knockoutRounds > 0
  const rounds = Map.groupBy(tournament.fixtures, (f) => `${f.isKnockout ? 1 : 0}-${String(f.round).padStart(3, '0')}`)
  // A fase mais recente primeiro quando o mata-mata começou.
  const ordered = [...rounds.entries()].sort(([a], [b]) => (hasKnockout && a[0] !== b[0] ? b.localeCompare(a) : a.localeCompare(b)))
  const needsPenalties = editing?.fixture.isKnockout === true && home !== null && home === away
  const url = `/api/tournaments/${tournament.id}/fixtures/${editing?.fixture.id}`

  function edit(fixture: Fixture, kind: 'result' | 'schedule') {
    setHome(fixture.homeScore)
    setAway(fixture.awayScore)
    setHomePenalties(fixture.homePenalties)
    setAwayPenalties(fixture.awayPenalties)
    const date = fixture.playsAt ? new Date(fixture.playsAt) : null
    setPlaysAt(date ? new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16) : '')
    setEditing({ fixture, kind })
  }
  const submit = (action: () => Promise<unknown>, message: string) => void run(action, message).then((ok) => ok && setEditing(null))
  const form = { pending, onClose: () => setEditing(null) }

  const side = (id: string | null, fixture: Fixture) => {
    const team = id ? teams.get(id) : undefined
    return (
      <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
        {team && <TeamColor color={team.color} />}
        <Typography fontWeight={fixture.winnerId === id && id ? 700 : 500} textColor={team ? undefined : 'text.secondary'}>{team?.name ?? 'A definir'}</Typography>
      </Stack>
    )
  }

  return (
    <>
      {ordered.map(([key, fixtures]) => (
        <Section key={key} icon="calendar" title={fixtures[0].isKnockout ? knockoutRoundName(fixtures[0].round, knockoutRounds) : `Rodada ${fixtures[0].round}`}>
          <Rows label="Jogos">
            {fixtures.map((fixture) => {
              const isDefined = fixture.homeTeamId !== null && fixture.awayTeamId !== null
              const canEdit = tournament.isOrganizer && isDefined && (fixture.isKnockout || !hasKnockout)
              return (
                <Row key={fixture.id} end={tournament.isOrganizer && (
                  <>
                    {canEdit && <Button size="small" variant="outlined" onClick={() => edit(fixture, 'result')}>{fixture.homeScore === null ? 'Lançar placar' : 'Corrigir'}</Button>}
                    {fixture.homeScore === null && <Button size="small" variant="text" onClick={() => edit(fixture, 'schedule')}>{fixture.playsAt ? 'Mudar data' : 'Marcar data'}</Button>}
                  </>
                )}>
                  {side(fixture.homeTeamId, fixture)}
                  <Typography fontWeight={700}>{fixture.homeScore === null ? 'x' : `${fixture.homeScore} x ${fixture.awayScore}`}</Typography>
                  {side(fixture.awayTeamId, fixture)}
                  {fixture.homePenalties !== null && <Typography fontSize={14} textColor="text.secondary">({fixture.homePenalties} x {fixture.awayPenalties} nos pênaltis)</Typography>}
                  <Typography fontSize={14} textColor="text.secondary">{[fixture.group && groupName(fixture.group), fixture.playsAt && formatDateTime(fixture.playsAt)].filter(Boolean).join(' · ')}</Typography>
                </Row>
              )
            })}
          </Rows>
        </Section>
      ))}
      {editing?.kind === 'result' && (
        <FormModal
          {...form} title="Placar" submitLabel="Salvar placar"
          disabled={home === null || away === null || (home === away && !tournament.allowsDraw) || (needsPenalties && (homePenalties === null || awayPenalties === null || homePenalties === awayPenalties))}
          onSubmit={() => submit(() => api.put(`${url}/result`, { homeScore: home, awayScore: away, penalties: needsPenalties ? { home: homePenalties, away: awayPenalties } : null }), 'Placar salvo.')}
        >
          <ScorePair unit={unit} names={[teams.get(editing.fixture.homeTeamId!)!.name, teams.get(editing.fixture.awayTeamId!)!.name]} values={[home, away]} onChange={[setHome, setAway]} />
          {!tournament.allowsDraw && <Typography fontSize={14} textColor="text.secondary">Esta modalidade não tem empate.</Typography>}
          {needsPenalties && <ScorePair unit="pênaltis" names={[teams.get(editing.fixture.homeTeamId!)!.name, teams.get(editing.fixture.awayTeamId!)!.name]} values={[homePenalties, awayPenalties]} onChange={[setHomePenalties, setAwayPenalties]} />}
        </FormModal>
      )}
      {editing?.kind === 'schedule' && (
        <FormModal {...form} title="Data do jogo" submitLabel="Salvar data" onSubmit={() => submit(() => api.put(`${url}/schedule`, { playsAt: playsAt ? new Date(playsAt).toISOString() : null }), 'Data salva.')}>
          <TextField label="Data e hora" type="datetime-local" value={playsAt} onChange={setPlaysAt} helperText="Deixe vazio para desmarcar." />
        </FormModal>
      )}
    </>
  )
}

function ScorePair({ unit, names, values, onChange }: { unit: string; names: [string, string]; values: [number | null, number | null]; onChange: [(v: number | null) => void, (v: number | null) => void] }) {
  return (
    <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
      {names.map((name, i) => <NumberField key={i} label={`${name} (${unit})`} min={0} max={300} value={values[i]} onChange={onChange[i]} />)}
    </Box>
  )
}
