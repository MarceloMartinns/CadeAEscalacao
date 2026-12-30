import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, NumberField, TextField, Typography } from '@tessera-ts/assets'
import { useState, type ReactNode } from 'react'
import { api, useAction } from '../../api/client'
import type { Entrant, Fixture, TournamentDetails } from '../../api/types'
import { Section } from '../../components/Section'
import { FormDrawer } from '../../components/SideDrawer'
import { StatsFields } from '../../components/StatsFields'
import { formatDateTime } from '../../lib/format'
import { groupName, scoreUnit } from '../../lib/labels'
import { fromStats, hasPlayerStats, statInfo, statsProblems, statText, toStats } from '../../lib/stats'
import { useBrand } from '../../theme/brand'
import { EntrantMark } from './EntrantMark'

interface Props { tournament: TournamentDetails }

/** "Final", "Semifinal"... conforme quantas fases faltam. */
function knockoutRoundName(round: number, rounds: number) {
  return ['Final', 'Semifinal', 'Quartas de final', 'Oitavas de final'][rounds - round] ?? `Fase ${round}`
}

/** Todos os jogos, uma rodada por painel, lado a lado quando há largura. */
export function Fixtures({ tournament }: Props) {
  const [editing, setEditing] = useState<{ fixture: Fixture; kind: 'result' | 'schedule' } | null>(null)
  const entrants = new Map(tournament.entrants.map((e) => [e.id, e]))
  const knockoutRounds = Math.max(0, ...tournament.fixtures.filter((f) => f.isKnockout).map((f) => f.round))
  const hasKnockout = knockoutRounds > 0
  const rounds = Map.groupBy(tournament.fixtures, (f) => `${f.isKnockout ? 1 : 0}-${String(f.round).padStart(3, '0')}`)
  // A fase mais recente primeiro quando o mata-mata começou.
  const ordered = [...rounds.entries()].sort(([a], [b]) => (hasKnockout && a[0] !== b[0] ? b.localeCompare(a) : a.localeCompare(b)))
  const close = () => setEditing(null)

  return (
    <>
      <Box sx={{ display: 'grid', columnGap: 2.5, alignItems: 'start', gridTemplateColumns: 'repeat(auto-fit, minmax(min(420px, 100%), 1fr))' }}>
        {ordered.map(([key, fixtures]) => {
          const name = fixtures[0].isKnockout ? knockoutRoundName(fixtures[0].round, knockoutRounds) : `Rodada ${fixtures[0].round}`
          return (
            <Section key={key} icon={fixtures[0].isKnockout ? 'trophy' : 'calendar'} title={name}>
              <Box component="ul" aria-label={`Jogos: ${name}`} sx={{ listStyle: 'none', m: 0, p: 0, display: 'grid', gap: 1.5 }}>
                {fixtures.map((fixture) => {
                  const [home, away] = [fixture.homeId, fixture.awayId].map((id) => (id ? entrants.get(id) : undefined))
                  const match = `${home?.name} x ${away?.name}`
                  const canScore = home && away && (fixture.isKnockout || !hasKnockout)
                  const isPending = fixture.homeScore === null
                  return (
                    <Match key={fixture.id} fixture={fixture} home={home} away={away} tieBreak={tournament.settings.modality ? 'nos pênaltis' : 'no desempate'}>
                      {tournament.isOrganizer && (canScore || isPending) && (
                        <>
                          {canScore && <Button size="small" variant={isPending ? 'outlined' : 'text'} aria-label={`${isPending ? 'Lançar placar' : 'Corrigir placar'}: ${match}`} onClick={() => setEditing({ fixture, kind: 'result' })}>{isPending ? 'Lançar placar' : 'Corrigir placar'}</Button>}
                          {isPending && <Button size="small" variant="text" aria-label={`${fixture.playsAt ? 'Mudar data' : 'Marcar data'}${home && away ? `: ${match}` : ''}`} onClick={() => setEditing({ fixture, kind: 'schedule' })}>{fixture.playsAt ? 'Mudar data' : 'Marcar data'}</Button>}
                        </>
                      )}
                    </Match>
                  )
                })}
              </Box>
            </Section>
          )
        })}
      </Box>
      {editing?.kind === 'result' && <ResultForm tournament={tournament} fixture={editing.fixture} home={entrants.get(editing.fixture.homeId!)!} away={entrants.get(editing.fixture.awayId!)!} onClose={close} />}
      {editing?.kind === 'schedule' && <ScheduleForm tournament={tournament} fixture={editing.fixture} onClose={close} />}
    </>
  )
}

interface MatchProps { fixture: Fixture; home?: Entrant; away?: Entrant; tieBreak: string; children?: ReactNode }

/** Um jogo: os dois lados com o placar no meio, o que cada jogador fez e os botões. */
function Match({ fixture, home, away, tieBreak, children }: MatchProps) {
  const { surface } = useBrand()
  const stats = toStats(fixture.stats)
  const about = [fixture.group && groupName(fixture.group), fixture.playsAt && formatDateTime(fixture.playsAt)].filter(Boolean).join(' · ')
  const score = fixture.homeScore === null ? 'x' : `${fixture.homeScore} x ${fixture.awayScore}`

  const side = (entrant: Entrant | undefined, isHome: boolean) => {
    const lines = statInfo.map(({ key, title }) => ({ key, title, text: statText(entrant?.players ?? [], stats, key) })).filter((line) => line.text)
    return (
      <Box sx={{ minWidth: 0, textAlign: isHome ? 'right' : 'left' }}>
        {/* No celular a marca fica em cima do nome, que assim tem mais largura. */}
        <Stack sx={{ gap: { xs: 0.5, sm: 1 }, minHeight: 40, flexDirection: { xs: 'column', sm: isHome ? 'row-reverse' : 'row' }, alignItems: { xs: isHome ? 'flex-end' : 'flex-start', sm: 'center' } }}>
          {entrant && <EntrantMark entrant={entrant} />}
          <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
            <Typography fontWeight={entrant && fixture.winnerId === entrant.id ? 700 : 500} textColor={entrant ? undefined : 'text.secondary'}>{entrant?.name ?? 'A definir'}</Typography>
          </Box>
        </Stack>
        {/* Os gols vêm sem título, como em qualquer placar. */}
        {lines.map(({ key, title, text }) => <Typography key={key} fontSize={14} textColor="text.secondary">{key === 'goals' ? text : `${title}: ${text}`}</Typography>)}
      </Box>
    )
  }

  return (
    <Box component="li" sx={{ px: 1.5, py: 1.25, borderRadius: '12px', border: '1px solid', borderColor: surface.line, bgcolor: surface.soft }}>
      {about && <Box sx={{ mb: 0.5, textAlign: 'center' }}><Typography fontSize={14} textColor="text.secondary">{about}</Typography></Box>}
      <Box sx={{ display: 'grid', columnGap: { xs: 1, sm: 1.5 }, alignItems: 'start', gridTemplateColumns: 'minmax(0, 1fr) auto minmax(0, 1fr)' }}>
        {side(home, true)}
        {/* Sem isto, a fonte troca o x por × em alguns placares e em outros não. */}
        <Box sx={{ minWidth: { xs: 56, sm: 72 }, minHeight: 40, display: 'grid', placeItems: 'center', fontFeatureSettings: '"calt" 0' }}><Typography fontSize={fixture.homeScore === null ? 16 : 22} fontWeight={700}>{score}</Typography></Box>
        {side(away, false)}
      </Box>
      {fixture.homePenalties !== null && <Box sx={{ textAlign: 'center' }}><Typography fontSize={14} textColor="text.secondary">({fixture.homePenalties} x {fixture.awayPenalties} {tieBreak})</Typography></Box>}
      {children && <Stack direction="row" sx={{ mt: 0.75, gap: 1, flexWrap: 'wrap', justifyContent: 'center' }}>{children}</Stack>}
    </Box>
  )
}

function ResultForm({ tournament, fixture, home, away, onClose }: Props & { fixture: Fixture; home: Entrant; away: Entrant; onClose: () => void }) {
  const { run, pending } = useAction()
  const [homeScore, setHomeScore] = useState(fixture.homeScore)
  const [awayScore, setAwayScore] = useState(fixture.awayScore)
  const [homePenalties, setHomePenalties] = useState(fixture.homePenalties)
  const [awayPenalties, setAwayPenalties] = useState(fixture.awayPenalties)
  const [stats, setStats] = useState(() => toStats(fixture.stats))
  const { modality, allowsDraw } = tournament.settings
  const isTied = homeScore !== null && homeScore === awayScore
  const needsPenalties = fixture.isKnockout && isTied
  const teams = [{ ...home, score: homeScore }, { ...away, score: awayScore }]
  const names: [string, string] = [home.name, away.name]
  const hasStats = hasPlayerStats(modality) && teams.some((team) => team.players.length > 0)
  const isInvalid = homeScore === null || awayScore === null || (isTied && !allowsDraw)
    || (needsPenalties && (homePenalties === null || awayPenalties === null || homePenalties === awayPenalties))
    || (hasStats && statsProblems(teams, stats).length > 0)

  return (
    <FormDrawer
      title="Placar" submitLabel="Salvar placar" pending={pending} disabled={isInvalid} onClose={onClose}
      onSubmit={() => void run(() => api.put(`/api/tournaments/${tournament.id}/fixtures/${fixture.id}/result`, {
        homeScore, awayScore, penalties: needsPenalties ? { home: homePenalties, away: awayPenalties } : null, stats: hasStats ? fromStats(stats) : [],
      }), 'Placar salvo.').then((ok) => ok && onClose())}
    >
      <ScorePair unit={modality && scoreUnit[modality]} names={names} values={[homeScore, awayScore]} onChange={[setHomeScore, setAwayScore]} />
      {!allowsDraw && <Typography fontSize={14} textColor="text.secondary">Este campeonato não tem empate.</Typography>}
      {/* Só o futebol desempata nos pênaltis. */}
      {needsPenalties && <ScorePair unit={modality ? 'pênaltis' : 'desempate'} names={names} values={[homePenalties, awayPenalties]} onChange={[setHomePenalties, setAwayPenalties]} />}
      {hasStats && <StatsFields teams={teams} value={stats} onChange={setStats} />}
    </FormDrawer>
  )
}

function ScheduleForm({ tournament, fixture, onClose }: Props & { fixture: Fixture; onClose: () => void }) {
  const { run, pending } = useAction()
  const [playsAt, setPlaysAt] = useState(() => {
    const date = fixture.playsAt ? new Date(fixture.playsAt) : null
    return date ? new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16) : ''
  })
  return (
    <FormDrawer title="Data do jogo" submitLabel="Salvar data" pending={pending} onClose={onClose} onSubmit={() => void run(() => api.put(`/api/tournaments/${tournament.id}/fixtures/${fixture.id}/schedule`, { playsAt: playsAt ? new Date(playsAt).toISOString() : null }), 'Data salva.').then((ok) => ok && onClose())}>
      <TextField label="Data e hora" type="datetime-local" value={playsAt} onChange={setPlaysAt} helperText="Deixe vazio para desmarcar." />
    </FormDrawer>
  )
}

function ScorePair({ unit, names, values, onChange }: { unit: string | null; names: [string, string]; values: [number | null, number | null]; onChange: [(v: number | null) => void, (v: number | null) => void] }) {
  return (
    <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
      {names.map((name, i) => <NumberField key={i} label={unit ? `${name} (${unit})` : name} min={0} max={300} value={values[i]} onChange={onChange[i]} />)}
    </Box>
  )
}
