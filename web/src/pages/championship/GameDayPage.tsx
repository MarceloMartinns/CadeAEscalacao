import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Alert, Button, Card, Chip, NumberField, Select, ToggleGroup, Typography } from '@tessera-ts/assets'
import type { TemplateIconName } from '@tessera-ts/templates'
import { useState } from 'react'
import { useParams } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { ChampionshipDetails, GameDayDetails, GameEntry, Side } from '../../api/types'
import { Async } from '../../components/Async'
import { GuestField } from '../../components/GuestField'
import { StatsFields } from '../../components/StatsFields'
import { FormDrawer } from '../../components/SideDrawer'
import { Page } from '../../components/Page'
import { PositionPills } from '../../components/Positions'
import { HeroButton, HeroChip } from '../../components/PageHero'
import { nameOf, PlayerRow, seasonIdOn } from '../../components/PlayerProfile'
import { Columns, Rows, Section, Toolbar } from '../../components/Section'
import { formatLongDate, formatResult } from '../../lib/format'
import { countOf, gameStatusLabel, kindLabel, scoreUnit } from '../../lib/labels'
import { fromStats, hasPlayerStats, statsProblems, toStats } from '../../lib/stats'
import { SIDES, teamsOf } from '../../lib/teams'
import { GameDateDrawer } from './GameDate'
import { ShareGameDrawer } from './ShareGameDrawer'
import { PlayerSummary, TeamComparison } from './TeamComparison'

const scopeOf = (day: GameDayDetails, championship?: ChampionshipDetails) => ({
  clubId: day.clubId,
  championshipId: day.championshipId,
  seasonId: seasonIdOn(day.date, championship),
})

interface Props { day: GameDayDetails; championship?: ChampionshipDetails }

/** Siglas das posições de quem está na lista, ou o aviso de que a pessoa ainda não marcou nenhuma. */
function EntryPositions({ entry }: { entry: GameEntry }) {
  if (entry.positions.length > 0) return <PositionPills positions={entry.positions} />
  return entry.person && <Typography fontSize={14} textColor="text.secondary">sem posição</Typography>
}

export function GameDayPage() {
  const { id } = useParams()
  const query = useGet<GameDayDetails>(`/api/game-days/${id}`)
  const day = query.data
  const championship = useGet<ChampionshipDetails>(day ? `/api/championships/${day.championshipId}` : null).data
  const [isMoving, setIsMoving] = useState(false)
  const [isSharing, setIsSharing] = useState(false)
  return (
    <Page
      clubId={day?.clubId}
      title={day ? formatLongDate(day.date) : 'Jogo'}
      icon="calendar"
      subtitle={day?.championshipName}
      badges={day && <HeroChip label={gameStatusLabel[day.status]} danger={day.status === 'Cancelled'} />}
      actions={day && championship && (
        <>
          <HeroButton onClick={() => setIsSharing(true)}>Enviar no WhatsApp</HeroButton>
          {day.permissions.isBoard && day.status !== 'Cancelled' && <HeroButton onClick={() => setIsMoving(true)}>Alterar data</HeroButton>}
        </>
      )}
      breadcrumbs={day && [{ label: 'Clubes', href: '/clubes' }, { label: day.championshipName, href: `/campeonatos/${day.championshipId}?aba=jogos` }, { label: 'Jogo' }]}
    >
      <Async query={query}>
        {(data) => (
          <>
            {data.status === 'ListOpen' && <OpenList day={data} championship={championship} />}
            {(data.status === 'Drafting' || data.status === 'WaitingPartnerChoice') && <Draft day={data} championship={championship} />}
            {(data.status === 'LineupReady' || data.status === 'Finished') && <Lineup day={data} championship={championship} />}
            {data.status === 'Cancelled' && <Alert severity="info">Este jogo foi cancelado.</Alert>}
          </>
        )}
      </Async>
      {isSharing && day && championship && <ShareGameDrawer day={day} settings={championship.settings} onClose={() => setIsSharing(false)} />}
      {isMoving && day && championship && <GameDateDrawer game={day} seasons={championship.seasons} onClose={() => setIsMoving(false)} />}
    </Page>
  )
}

function OpenList({ day, championship }: Props) {
  const { run, pending } = useAction()
  const [dialog, setDialog] = useState<'add' | 'cancel' | null>(null)
  const [personIds, setPersonIds] = useState<string[]>([])
  const [isAssigning, setIsAssigning] = useState(false)
  const { isBoard, canManageList, canSignUp, canSetPartner, canAssignSides, myEntryId } = day.permissions
  const url = `/api/game-days/${day.id}`
  const openSpots = day.capacity - day.playing.length
  const listed = new Set([...day.playing, ...day.waiting].map((e) => e.person?.id))
  const usesRecent = championship?.settings.substitutes.order === 'RecentAppearances'
  const close = () => setDialog(null)
  const submit = (action: () => Promise<unknown>, message: string) => void run(action, message).then((ok) => ok && close())

  const list = (title: string, icon: TemplateIconName, entries: GameEntry[], empty: string) => (
    <Section title={title} icon={icon}>
      {entries.length === 0 ? <Typography textColor="text.secondary">{empty}</Typography> : (
        <Rows label={title}>
          {entries.map((entry, index) => (
            <PlayerRow key={entry.id} entry={entry} scope={scopeOf(day, championship)} end={(canManageList || entry.id === myEntryId) && (
              <Button size="small" variant="text" textColor="error.main" disabled={pending} aria-label={`Tirar ${nameOf(entry)} da lista`} onClick={() => void run(() => api.delete(`${url}/entries/${entry.id}`), `${nameOf(entry)} saiu da lista.`)}>Tirar</Button>
            )}>
              <Typography textColor="text.secondary" width={28}>{index + 1}.</Typography>
              <Typography fontWeight={entry.id === myEntryId ? 700 : 600}>{nameOf(entry)}{entry.id === myEntryId && ' (você)'}</Typography>
              <EntryPositions entry={entry} />
              {entry.id === day.coachEntryId && <Chip label="professor" color="info" />}
              {entry.id === day.partnerEntryId && <Chip label="dupla" color="info" />}
              {entry.kind && entry.kind !== 'Regular' && <Chip label={kindLabel[entry.kind]} color="neutral" />}
              {usesRecent && entry.kind !== 'Regular' && entry.person && <Typography fontSize={14} textColor="text.secondary">{entry.recentGames} dos últimos {championship!.settings.substitutes.recentGames} jogos</Typography>}
            </PlayerRow>
          ))}
        </Rows>
      )}
    </Section>
  )

  if (isAssigning && canAssignSides) {
    return (
      <>
        <CoachSection day={day} />
        <AssignSides
          day={day} championship={championship} title="Escalar os times" description="O professor e a dupla ficam de fora. Clique em um jogador para ver a ficha. Ao enviar, a lista fecha e a dupla escolhe o time dela."
          actions={<Button variant="outlined" onClick={() => setIsAssigning(false)}>Voltar para a lista</Button>}
        />
      </>
    )
  }

  return (
    <>
      <CoachSection day={day} />
      {(canSignUp || myEntryId || canManageList) && <Toolbar>
        {canAssignSides && <Button onClick={() => setIsAssigning(true)}>Iniciar escalação</Button>}
        {canSignUp && <Button variant={canAssignSides ? 'outlined' : 'contained'} disabled={pending} onClick={() => void run(() => api.post(`${url}/entries`), 'Seu nome está na lista.')}>Colocar meu nome</Button>}
        {myEntryId && <Button variant="outlined" disabled={pending} onClick={() => void run(() => api.delete(`${url}/entries/${myEntryId}`), 'Você saiu da lista.')}>Não vou, tirar meu nome</Button>}
        {canManageList && (
          <>
            <Button variant="outlined" onClick={() => { setPersonIds([]); setDialog('add') }}>Colocar jogadores</Button>
            <Button variant="outlined" disabled={pending} onClick={() => void run(() => api.post(`${url}/hired-goalkeepers`), 'Goleiro de aluguel na lista.')}>Goleiro de aluguel</Button>
          </>
        )}
        {canSetPartner && !canAssignSides && <Typography fontSize={18} fontWeight={700} textColor="error.main">Indique a dupla para iniciar a escalação.</Typography>}
        {isBoard && <Box sx={{ ml: 'auto' }}><Button variant="text" textColor="error.main" onClick={() => setDialog('cancel')}>Cancelar jogo</Button></Box>}
      </Toolbar>}
      <Columns>
        {list(`Vão jogar (${day.playing.length} de ${day.capacity})`, 'groups', day.playing, 'Ninguém na lista.')}
        {list('Suplência', 'clock', day.waiting, openSpots > 0 ? `${openSpots} ${openSpots === 1 ? 'vaga aberta' : 'vagas abertas'}. Suplentes que colocarem o nome entram direto.` : 'Ninguém esperando vaga.')}
      </Columns>
      {day.out.length > 0 && <Typography textColor="text.secondary">Não vão: {day.out.map(nameOf).join(', ')}.</Typography>}

      {dialog === 'add' && (
        <FormDrawer title="Colocar jogadores na lista" submitLabel={personIds.length > 1 ? `Colocar ${personIds.length} na lista` : 'Colocar na lista'} pending={pending} disabled={personIds.length === 0} onClose={close} onSubmit={() => submit(() => api.post(`${url}/entries`, { personIds }), personIds.length > 1 ? `${personIds.length} nomes colocados na lista.` : 'Nome colocado na lista.')}>
          <Select label="Membros do clube" multiple searchable helperText="Marque quantas quiser. Elas entram na ordem em que você marcar." value={personIds} onChange={setPersonIds} options={(championship?.players ?? []).filter((p) => !listed.has(p.person.id)).map((p) => ({ value: p.person.id, label: `${p.person.name} (${kindLabel[p.kind].toLowerCase()})` }))} />
          {isBoard && championship && (
            <GuestField clubId={championship.clubId} onCreated={(id) => setPersonIds((ids) => [...ids, id])} />
          )}
        </FormDrawer>
      )}
      {dialog === 'cancel' && (
        <FormDrawer danger title="Cancelar o jogo" submitLabel="Cancelar jogo" pending={pending} onClose={close} onSubmit={() => submit(() => api.post(`${url}/cancel`), 'Jogo cancelado.')}>
          <Typography>A lista é encerrada e ninguém pontua. Depois dá para abrir outra lista na mesma data.</Typography>
        </FormDrawer>
      )}
    </>
  )
}

/** Professor e dupla do jogo. A diretoria troca os dois; o professor, só a dupla. */
function CoachSection({ day, actions }: { day: GameDayDetails; actions?: React.ReactNode }) {
  const { run, pending } = useAction()
  const people = [...day.playing, ...day.waiting].filter((e) => e.person !== null)
  const coach = people.find((e) => e.id === day.coachEntryId)
  const partner = people.find((e) => e.id === day.partnerEntryId)
  const { isBoard, canSetPartner } = day.permissions
  const url = `/api/game-days/${day.id}`
  const isChoosing = day.status === 'WaitingPartnerChoice'

  return (
    <Section title="Professor e dupla" icon="person" description={`O professor monta os times sem ele e sem a dupla. Depois a dupla escolhe um time e o professor vai para o outro.${isChoosing && canSetPartner ? ' Trocar agora desfaz os times montados.' : ''}`} actions={actions}>
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
        {isBoard
          ? <Select label="Professor" searchable value={day.coachEntryId} disabled={pending} helperText={coach ? undefined : 'Indique o professor deste jogo.'} options={people.filter((e) => e.kind === 'Regular').map((e) => ({ value: e.id, label: nameOf(e) }))} onChange={(entryId) => entryId && entryId !== day.coachEntryId && void run(() => api.put(`${url}/coach`, { entryId }), 'Professor alterado.')} />
          : <Typography>Professor: <strong>{coach ? nameOf(coach) : 'a definir'}</strong></Typography>}
        {canSetPartner
          ? <Select label="Dupla" searchable value={day.partnerEntryId} disabled={pending} helperText={partner ? undefined : `${nameOf(coach)} está sem dupla neste jogo. Indique a dupla do dia.`} options={people.filter((e) => e !== coach).map((e) => ({ value: e.id, label: nameOf(e) }))} onChange={(entryId) => entryId && entryId !== day.partnerEntryId && void run(() => api.put(`${url}/partner`, { entryId }), 'Dupla alterada.')} />
          : <Typography>Dupla: <strong>{partner ? nameOf(partner) : 'a definir'}</strong></Typography>}
      </Box>
    </Section>
  )
}

function Draft({ day, championship }: Props) {
  const { run, pending } = useAction()
  const coach = day.playing.find((e) => e.id === day.coachEntryId)
  const partner = day.playing.find((e) => e.id === day.partnerEntryId)
  const others = day.playing.filter((e) => e !== coach && e !== partner)
  const { isBoard, canManageList, canAssignSides, canChooseSide } = day.permissions
  const teams = teamsOf(day)
  const [isRedoing, setIsRedoing] = useState(false)
  const url = `/api/game-days/${day.id}`
  const isChoosing = day.status === 'WaitingPartnerChoice'

  return (
    <>
      <CoachSection day={day} actions={canManageList && <Button variant="outlined" disabled={pending} onClick={() => void run(() => api.post(`${url}/reopen`), 'Lista reaberta.')}>Reabrir lista</Button>} />
      {isChoosing && !isRedoing && (
        <Section
          title="Times montados" icon="groups" description={`${nameOf(partner)} escolhe um time; ${nameOf(coach)} vai para o outro.`}
          actions={canAssignSides && <Button variant="outlined" onClick={() => setIsRedoing(true)}>Editar times</Button>}
        >
          <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
            {SIDES.map((side) => (
              <SideCard key={side} day={day} championship={championship} side={side} entries={others.filter((e) => e.side === side)}>
                {canChooseSide && <Button fullWidth disabled={pending} backgroundColor={teams[side].button.color} textColor={teams[side].button.text} hover={{ backgroundColor: teams[side].button.color }} onClick={() => void run(() => api.put(`${url}/choice`, { side }), 'Escalação pronta!')}>{isBoard && day.permissions.myEntryId !== partner?.id ? `${nameOf(partner)} escolheu ${teams[side].name}` : `Escolher ${teams[side].name}`}</Button>}
              </SideCard>
            ))}
          </Box>
          <Box sx={{ mt: 2.5 }}><TeamComparison day={day} championship={championship} sides={{ A: others.filter((e) => e.side === 'A'), B: others.filter((e) => e.side === 'B') }} /></Box>
        </Section>
      )}
      {canAssignSides && (!isChoosing || isRedoing) && (
        <AssignSides
          // Trocar quem escala ou a dupla recomeça a escolha dos times.
          key={`${day.coachEntryId}-${day.partnerEntryId}`} day={day} championship={championship} title={isChoosing ? 'Editar os times' : 'Montar os times'} onSaved={() => setIsRedoing(false)}
          description="O professor e a dupla ficam de fora até a dupla escolher. Clique em um jogador para ver a ficha." actions={isChoosing && <Button variant="outlined" onClick={() => setIsRedoing(false)}>Voltar</Button>}
        />
      )}
      {!canAssignSides && !isChoosing && partner && <Alert severity="info">{nameOf(coach)} está montando os times.</Alert>}
    </>
  )
}

interface AssignSidesProps extends Props { title: string; description: string; actions?: React.ReactNode; onSaved?: () => void }

/** Divide os jogadores nos times A e B e mostra os dois se formando. Com a escalação pronta, professor e dupla já aparecem no time deles. */
function AssignSides({ day, championship, title, description, actions, onSaved }: AssignSidesProps) {
  const { run, pending } = useAction()
  const teams = teamsOf(day)
  const isReady = day.status === 'LineupReady'
  const isFixed = (entry: GameEntry) => entry.id === day.coachEntryId || entry.id === day.partnerEntryId
  const others = day.playing.filter((e) => !isFixed(e))
  const [sides, setSides] = useState<Record<string, Side>>(() => Object.fromEntries(others.flatMap((e) => (e.side ? [[e.id, e.side]] : []))))
  const membersOf = (side: Side) => day.playing.filter((e) => (isFixed(e) ? e.side : sides[e.id]) === side)
  const idsOf = (side: Side) => others.filter((e) => sides[e.id] === side).map((e) => e.id)
  const missing = others.filter((e) => !sides[e.id]).length
  const [countA, countB] = [membersOf('A').length, membersOf('B').length]
  const isBalanced = Math.abs(countA - countB) <= 1

  return (
    <Section icon="groups" title={title} description={description} actions={actions}>
      <Box sx={{ display: 'grid', gap: 2.5, alignItems: 'start', gridTemplateColumns: { xs: 'minmax(0, 1fr)', lg: 'minmax(0, 2fr) minmax(0, 3fr)' } }}>
        <Rows label="Jogadores para dividir">
          {others.map((entry) => (
            <PlayerRow key={entry.id} entry={entry} scope={scopeOf(day, championship)} end={(
              <ToggleGroup
                label={`Time de ${nameOf(entry)}`} size="small" value={sides[entry.id] ?? null} options={SIDES.map((side) => ({ value: side, label: teams[side].short, 'aria-label': teams[side].name }))}
                selectedColor={teams[sides[entry.id] ?? 'A'].button.color} selectedTextColor={teams[sides[entry.id] ?? 'A'].button.text} onChange={(side) => side && setSides((current) => ({ ...current, [entry.id]: side as Side }))}
              />
            )}>
              {/* No celular o texto quebra antes de empurrar os botões A e B para baixo. */}
              <Box sx={{ minWidth: 0, maxWidth: { xs: 'calc(100vw - 200px)', sm: 'none' } }}>
                <Stack direction="row" sx={{ columnGap: 1, rowGap: 0.5, flexWrap: 'wrap', alignItems: 'center' }}>
                  <Typography fontWeight={600}>{nameOf(entry)}</Typography>
                  <EntryPositions entry={entry} />
                </Stack>
                <PlayerSummary entry={entry} day={day} championship={championship} />
              </Box>
            </PlayerRow>
          ))}
        </Rows>
        <Stack sx={{ gap: 2.5, minWidth: 0 }}>
          <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: 'minmax(0, 1fr)', sm: 'repeat(2, minmax(0, 1fr))' } }}>
            {SIDES.map((side) => <SideCard key={side} day={day} championship={championship} side={side} entries={membersOf(side)} />)}
          </Box>
          <TeamComparison day={day} championship={championship} sides={{ A: membersOf('A'), B: membersOf('B') }} />
        </Stack>
      </Box>
      <Stack direction="row" sx={{ mt: 2.5, gap: 2, alignItems: 'center', flexWrap: 'wrap' }}>
        <Button
          disabled={pending || missing > 0 || !isBalanced}
          onClick={() => void run(() => api.put(`/api/game-days/${day.id}/sides`, { sideA: idsOf('A'), sideB: idsOf('B') }), isReady ? 'Times atualizados.' : 'Times enviados. Falta a dupla escolher.').then((ok) => ok && onSaved?.())}
        >
          {isReady ? 'Salvar times' : 'Enviar times para a dupla'}
        </Button>
        <span role="status">
          <Typography component="span" fontWeight={600}>
            {missing > 0 ? (missing === 1 ? 'Falta 1 jogador' : `Faltam ${missing} jogadores`) : isBalanced ? 'Times completos.' : 'Os times podem ter no máximo um jogador de diferença.'}
          </Typography>
        </span>
      </Stack>
    </Section>
  )
}

function Lineup({ day, championship }: Props) {
  const { run, pending } = useAction()
  const [dialog, setDialog] = useState<'result' | 'replace' | 'cancel' | null>(null)
  const [scoreA, setScoreA] = useState(day.scoreA)
  const [scoreB, setScoreB] = useState(day.scoreB)
  const [stats, setStats] = useState(() => toStats(day.playing.map((e) => ({ ...e, playerId: e.id }))))
  const [leaving, setLeaving] = useState<string | null>(null)
  const [arriving, setArriving] = useState<string | null>(null)
  const [isEditing, setIsEditing] = useState(false)
  const teams = teamsOf(day)
  const isFinished = day.status === 'Finished'
  const { isBoard, canAssignSides } = day.permissions
  const playing = new Set(day.playing.map((e) => e.person?.id))
  const url = `/api/game-days/${day.id}`
  const unit = championship ? scoreUnit[championship.settings.modality] : 'pontos'
  const form = { pending, onClose: () => setDialog(null) }
  const hasStats = hasPlayerStats(championship?.settings.modality)
  const scoring = SIDES.map((side) => ({ name: teams[side].name, score: side === 'A' ? scoreA : scoreB, players: day.playing.filter((e) => e.side === side).map((e) => ({ id: e.id, name: nameOf(e) })) }))
  const submit = (action: () => Promise<unknown>, message: string) => void run(action, message).then((ok) => ok && setDialog(null))

  return (
    <>
      {isFinished && (
        <Scoreboard day={day}>
          {isBoard && <Button variant="outlined" onClick={() => setDialog('result')}>Corrigir placar</Button>}
        </Scoreboard>
      )}
      {canAssignSides && !isEditing && (
        <Toolbar>
          {isBoard && <Button onClick={() => setDialog('result')}>Lançar placar</Button>}
          <Button variant="outlined" onClick={() => setIsEditing(true)}>Editar times</Button>
          <Button variant="outlined" onClick={() => setDialog('replace')}>Trocar jogador</Button>
          {isBoard && <Button variant="text" textColor="error.main" onClick={() => setDialog('cancel')}>Cancelar jogo</Button>}
        </Toolbar>
      )}
      {canAssignSides && isEditing && (
        <AssignSides
          day={day} championship={championship} title="Editar os times" description="O professor e a dupla continuam no time deles." onSaved={() => setIsEditing(false)}
          actions={<Button variant="outlined" onClick={() => setIsEditing(false)}>Voltar</Button>}
        />
      )}
      {!isEditing && (
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
          {SIDES.map((side) => <SideCard key={side} day={day} championship={championship} side={side} entries={day.playing.filter((e) => e.side === side)} />)}
        </Box>
      )}
      {dialog === 'result' && (
        <FormDrawer {...form} title="Placar" submitLabel="Salvar placar" disabled={scoreA === null || scoreB === null || (!day.allowsDraw && scoreA === scoreB) || (hasStats && statsProblems(scoring, stats).length > 0)} onSubmit={() => submit(() => api.put(`${url}/result`, { scoreA, scoreB, stats: hasStats ? fromStats(stats) : [] }), 'Placar salvo. A classificação foi atualizada.')}>
          <NumberField label={`${teams.A.name} (${unit})`} min={0} max={300} value={scoreA} onChange={setScoreA} />
          <NumberField label={`${teams.B.name} (${unit})`} min={0} max={300} value={scoreB} onChange={setScoreB} helperText={day.allowsDraw ? undefined : 'Esta modalidade não tem empate.'} />
          {hasStats && <StatsFields teams={scoring} value={stats} onChange={setStats} />}
        </FormDrawer>
      )}
      {dialog === 'replace' && (
        <FormDrawer {...form} title="Trocar jogador" submitLabel="Trocar" disabled={!leaving || !arriving} onSubmit={() => submit(() => api.post(`${url}/replacements`, { entryId: leaving, personId: arriving }), 'Jogador trocado.')}>
          <Select label="Quem sai" searchable value={leaving} onChange={setLeaving} options={day.playing.map((e) => ({ value: e.id, label: `${nameOf(e)} (${teams[e.side ?? 'A'].name})` }))} />
          <Select label="Quem entra no lugar" searchable value={arriving} onChange={setArriving} options={(championship?.players ?? []).filter((p) => !playing.has(p.person.id)).map((p) => ({ value: p.person.id, label: p.person.name }))} />
        </FormDrawer>
      )}
      {dialog === 'cancel' && (
        <FormDrawer {...form} danger title="Cancelar o jogo" submitLabel="Cancelar jogo" onSubmit={() => submit(() => api.post(`${url}/cancel`), 'Jogo cancelado.')}>
          <Typography>A escalação é descartada e ninguém pontua.</Typography>
        </FormDrawer>
      )}
    </>
  )
}

/** Placar do jogo encerrado. Jogo antigo importado pode ter só o saldo. */
function Scoreboard({ day, children }: { day: GameDayDetails; children?: React.ReactNode }) {
  const hasScore = day.scoreA !== null && day.scoreB !== null
  const teams = teamsOf(day)
  const team = (side: Side) => <Typography fontSize={18} fontWeight={700} textColor={teams[side].ink}>{teams[side].name}</Typography>
  return (
    <Box sx={{ mb: 2.5 }}>
      <Card padding={20} borderRadius={16}>
        <Stack direction="row" sx={{ gap: { xs: 2, sm: 4 }, alignItems: 'center', justifyContent: 'center' }}>
          {hasScore && team('A')}
          <Typography fontSize={44} fontWeight={700}>{formatResult(day, teams)}</Typography>
          {hasScore && team('B')}
        </Stack>
        {children && <Box sx={{ mt: 1, textAlign: 'center' }}>{children}</Box>}
      </Card>
    </Box>
  )
}

function SideCard({ day, championship, side, entries, children }: Props & { side: Side; entries: GameEntry[]; children?: React.ReactNode }) {
  const team = teamsOf(day)[side]
  return (
    <Card padding={0} borderRadius={16}>
      <Stack direction="row" sx={{ px: 2, py: 1.5, gap: 1, justifyContent: 'space-between', alignItems: 'center', bgcolor: team.color, borderBottom: '1px solid', borderColor: 'divider' }}>
        <Typography component="h3" fontSize={18} fontWeight={700} textColor={team.text}>{team.name}</Typography>
        <Typography fontSize={14} textColor={team.text}>{entries.length} {entries.length === 1 ? 'jogador' : 'jogadores'}</Typography>
      </Stack>
      <Box sx={{ p: 2 }}>
        {entries.length === 0 && <Typography textColor="text.secondary">Ninguém ainda.</Typography>}
        <Rows label={team.name}>
          {entries.map((entry) => (
            <PlayerRow key={entry.id} entry={entry} scope={scopeOf(day, championship)}>
              <Typography fontWeight={600}>{nameOf(entry)}</Typography>
              {entry.positions.length > 0 && <PositionPills positions={entry.positions} />}
              {entry.id === day.coachEntryId && <Chip label="professor" color="info" />}
              {entry.id === day.partnerEntryId && <Chip label="dupla" color="info" />}
              {entry.goals > 0 && <Chip label={countOf(entry.goals, ['gol', 'gols'])} color="success" />}
              {entry.assists > 0 && <Chip label={countOf(entry.assists, ['assistência', 'assistências'])} />}
              {entry.yellowCards > 0 && <Chip label={countOf(entry.yellowCards, ['amarelo', 'amarelos'])} backgroundColor="#FDE68A" textColor="#422006" />}
              {entry.redCards > 0 && <Chip label={countOf(entry.redCards, ['vermelho', 'vermelhos'])} backgroundColor="#B91C1C" textColor="#FFFFFF" />}
            </PlayerRow>
          ))}
        </Rows>
        {children && <Box sx={{ pt: 2 }}>{children}</Box>}
      </Box>
    </Card>
  )
}
