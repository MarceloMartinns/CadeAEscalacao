import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Alert, Button, NumberField, Table, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { Fixture, TournamentDetails } from '../../api/types'
import { Async } from '../../components/Async'
import { FormDrawer } from '../../components/SideDrawer'
import { Page, PageTabs } from '../../components/Page'
import { HeroChip } from '../../components/PageHero'
import { PeriodFields, toPeriod, type PeriodDraft } from '../../components/PeriodFields'
import { Columns, Row, Rows, Section, Toolbar } from '../../components/Section'
import { formatDate, formatDateTime, formatSigned, parseDate } from '../../lib/format'
import { competitorLabel, countOf, formatLabel, scoreUnit, sportName, tournamentKindLabel, tournamentStatusLabel } from '../../lib/labels'
import { EntrantMark } from './EntrantMark'
import { MyEntry, Participants } from './Participants'
import { TournamentForm } from './TournamentForm'

interface Props { tournament: TournamentDetails }

const groupName = (group: number) => `Grupo ${String.fromCharCode(64 + group)}`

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
        <PageTabs label="Seções do campeonato" tabs={[games, ...(tournament.standings.length > 0 ? [standings] : []), participants]} />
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
  const entrants = new Map(tournament.entrants.map((e) => [e.id, e]))
  const { modality } = tournament.settings
  const unit = modality && scoreUnit[modality]
  // Só o futebol desempata nos pênaltis.
  const tieBreak = modality ? 'pênaltis' : 'desempate'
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
    const entrant = id ? entrants.get(id) : undefined
    return (
      <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
        {entrant && <EntrantMark entrant={entrant} />}
        <Typography fontWeight={fixture.winnerId === id && id ? 700 : 500} textColor={entrant ? undefined : 'text.secondary'}>{entrant?.name ?? 'A definir'}</Typography>
      </Stack>
    )
  }

  return (
    <>
      {ordered.map(([key, fixtures]) => (
        <Section key={key} icon="calendar" title={fixtures[0].isKnockout ? knockoutRoundName(fixtures[0].round, knockoutRounds) : `Rodada ${fixtures[0].round}`}>
          <Rows label="Jogos">
            {fixtures.map((fixture) => {
              const isDefined = fixture.homeId !== null && fixture.awayId !== null
              const canEdit = tournament.isOrganizer && isDefined && (fixture.isKnockout || !hasKnockout)
              return (
                <Row key={fixture.id} end={tournament.isOrganizer && (
                  <>
                    {canEdit && <Button size="small" variant="outlined" onClick={() => edit(fixture, 'result')}>{fixture.homeScore === null ? 'Lançar placar' : 'Corrigir'}</Button>}
                    {fixture.homeScore === null && <Button size="small" variant="text" onClick={() => edit(fixture, 'schedule')}>{fixture.playsAt ? 'Mudar data' : 'Marcar data'}</Button>}
                  </>
                )}>
                  {side(fixture.homeId, fixture)}
                  <Typography fontWeight={700}>{fixture.homeScore === null ? 'x' : `${fixture.homeScore} x ${fixture.awayScore}`}</Typography>
                  {side(fixture.awayId, fixture)}
                  {fixture.homePenalties !== null && <Typography fontSize={14} textColor="text.secondary">({fixture.homePenalties} x {fixture.awayPenalties} {modality ? 'nos pênaltis' : 'no desempate'})</Typography>}
                  <Typography fontSize={14} textColor="text.secondary">{[fixture.group && groupName(fixture.group), fixture.playsAt && formatDateTime(fixture.playsAt)].filter(Boolean).join(' · ')}</Typography>
                </Row>
              )
            })}
          </Rows>
        </Section>
      ))}
      {editing?.kind === 'result' && (
        <FormDrawer
          {...form} title="Placar" submitLabel="Salvar placar"
          disabled={home === null || away === null || (home === away && !tournament.settings.allowsDraw) || (needsPenalties && (homePenalties === null || awayPenalties === null || homePenalties === awayPenalties))}
          onSubmit={() => submit(() => api.put(`${url}/result`, { homeScore: home, awayScore: away, penalties: needsPenalties ? { home: homePenalties, away: awayPenalties } : null }), 'Placar salvo.')}
        >
          <ScorePair unit={unit} names={[entrants.get(editing.fixture.homeId!)!.name, entrants.get(editing.fixture.awayId!)!.name]} values={[home, away]} onChange={[setHome, setAway]} />
          {!tournament.settings.allowsDraw && <Typography fontSize={14} textColor="text.secondary">Este campeonato não tem empate.</Typography>}
          {needsPenalties && <ScorePair unit={tieBreak} names={[entrants.get(editing.fixture.homeId!)!.name, entrants.get(editing.fixture.awayId!)!.name]} values={[homePenalties, awayPenalties]} onChange={[setHomePenalties, setAwayPenalties]} />}
        </FormDrawer>
      )}
      {editing?.kind === 'schedule' && (
        <FormDrawer {...form} title="Data do jogo" submitLabel="Salvar data" onSubmit={() => submit(() => api.put(`${url}/schedule`, { playsAt: playsAt ? new Date(playsAt).toISOString() : null }), 'Data salva.')}>
          <TextField label="Data e hora" type="datetime-local" value={playsAt} onChange={setPlaysAt} helperText="Deixe vazio para desmarcar." />
        </FormDrawer>
      )}
    </>
  )
}

function ScorePair({ unit, names, values, onChange }: { unit: string | null; names: [string, string]; values: [number | null, number | null]; onChange: [(v: number | null) => void, (v: number | null) => void] }) {
  return (
    <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
      {names.map((name, i) => <NumberField key={i} label={unit ? `${name} (${unit})` : name} min={0} max={300} value={values[i]} onChange={onChange[i]} />)}
    </Box>
  )
}
