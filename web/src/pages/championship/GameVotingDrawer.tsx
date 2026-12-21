import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Alert, Button, Chip, Rating, Select, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { GameDaySummary, GameVoting, Side, VotingEntry, VotingResult } from '../../api/types'
import { Async } from '../../components/Async'
import { PlayerButton, type ProfileScope } from '../../components/PlayerProfile'
import { FormDrawer, SideDrawer } from '../../components/SideDrawer'
import { formatDate, formatLongDate, formatResult } from '../../lib/format'
import type { Team } from '../../lib/teams'
import { useBrand } from '../../theme/brand'

/** Quem jogou a partida e a votação dela: estrelas, craque e pereba. */
export function GameVotingDrawer({ game, teams, scope, onClose }: { game: GameDaySummary; teams: Record<Side, Team>; scope: ProfileScope; onClose: () => void }) {
  const query = useGet<GameVoting>(`/api/game-days/${game.id}/voting`)
  const { run, pending } = useAction()
  const [confirming, setConfirming] = useState(false)
  const [draft, setDraft] = useState<Draft>({ scores: {}, best: '', worst: '' })
  const { best, worst } = draft
  const given = Object.entries(draft.scores).flatMap(([entryId, score]) => (score ? [{ entryId, score }] : []))
  const voting = query.data

  return (
    <SideDrawer
      title={formatLongDate(game.date)} onClose={onClose}
      footer={voting && isVotingOn(voting) && <Button disabled={given.length === 0 && !best && !worst} onClick={() => setConfirming(true)}>Votar</Button>}
    >
      <Typography textColor="text.secondary" fontSize={14}>
        Placar: <strong>{formatResult(game, teams)}</strong>{game.coachName && <> · Professor: <strong>{game.coachName}</strong></>}
      </Typography>
      <Async query={query}>{(data) => <Ballot teams={teams} scope={scope} voting={data} draft={draft} onChange={(change) => setDraft((current) => ({ ...current, ...change }))} />}</Async>
      {confirming && voting && (
        <FormDrawer
          title="Confirmar voto" submitLabel="Confirmar voto" pending={pending} onClose={() => setConfirming(false)}
          onSubmit={() => void run(() => api.post(`/api/game-days/${game.id}/ballot`, { scores: given, bestEntryId: best || null, worstEntryId: worst || null }), 'Voto salvo.').then((ok) => ok && setConfirming(false))}
        >
          <Typography>Depois de confirmar, não dá para mudar nem completar o voto.</Typography>
          <Typography>Craque: <strong>{chosenIn(voting, best)}</strong><br />Pereba: <strong>{chosenIn(voting, worst)}</strong><br />Estrelas: <strong>{given.length} de {voting.entries.length - 1} jogadores</strong></Typography>
        </FormDrawer>
      )}
    </SideDrawer>
  )
}

/** Voto ainda não enviado. */
interface Draft { scores: Record<string, number | null>; best: string; worst: string }

const nameOf = (entry: VotingEntry) => entry.person?.name ?? 'Goleiro de aluguel'
const isVotingOn = ({ canVote, hasVoted }: GameVoting) => canVote && !hasVoted
const chosenIn = ({ entries }: GameVoting, id: string | null) => entries.filter((e) => e.id === id).map(nameOf)[0] ?? 'sem voto'

function Ballot({ teams, scope, voting, draft: { scores, best, worst }, onChange }: { teams: Record<Side, Team>; scope: ProfileScope; voting: GameVoting; draft: Draft; onChange: (change: Partial<Draft>) => void }) {
  const { surface } = useBrand()
  const isVoting = isVotingOn(voting)
  const candidates = (excluded: string) => [
    { value: '', label: 'Sem voto' },
    ...voting.entries.filter((e) => e.id !== voting.myEntryId && e.id !== excluded).map((e) => ({ value: e.id, label: nameOf(e) })),
  ]

  const side = (value: Side | null, title: string) => {
    const players = voting.entries.filter((e) => e.side === value)
    return players.length > 0 && (
      <Box component="section">
        <Typography component="h3" fontSize={15} fontWeight={700} textColor={value ? teams[value].ink : undefined}>{title}</Typography>
        <Box component="ul" aria-label={title} sx={{ listStyle: 'none', m: 0, p: 0 }}>
          {players.map((entry) => (
            <Box component="li" key={entry.id} sx={{ py: 1, borderBottom: `1px solid ${surface.line}` }}>
              <Stack direction="row" sx={{ gap: 1, minHeight: 28, alignItems: 'center', justifyContent: 'space-between' }}>
                {entry.person
                  ? <PlayerButton scope={scope} person={entry.person}><Typography component="span" fontWeight={600} fontSize={15}>{nameOf(entry)}</Typography></PlayerButton>
                  : <Typography fontWeight={600} fontSize={15}>{nameOf(entry)}</Typography>}
                {entry.id === voting.myEntryId ? <Chip label="você" color="neutral" /> : isVoting ? (
                  <Rating label={`Estrelas para ${nameOf(entry)}`} hideLabel value={scores[entry.id] ?? null} onChange={(score) => onChange({ scores: { ...scores, [entry.id]: score } })} />
                ) : entry.myScore !== null && <Rating label={`Suas estrelas para ${nameOf(entry)}`} hideLabel readOnly value={entry.myScore} />}
              </Stack>
              {entry.result && voting.ballots > 0 && <Result result={entry.result} />}
            </Box>
          ))}
        </Box>
      </Box>
    )
  }

  return (
    <Stack sx={{ gap: 2 }}>
      <Alert severity="info">{explain(voting)}</Alert>
      {voting.hasVoted && <Typography fontSize={14}>Seu craque: <strong>{chosenIn(voting, voting.myBestEntryId)}</strong> · Seu pereba: <strong>{chosenIn(voting, voting.myWorstEntryId)}</strong></Typography>}
      {isVoting && (
        <>
          <Select label="Craque da partida" searchable value={best} onChange={(id) => onChange({ best: id ?? '' })} options={candidates(worst)} />
          <Select label="Pereba da partida" searchable value={worst} onChange={(id) => onChange({ worst: id ?? '' })} options={candidates(best)} />
        </>
      )}
      {side('A', teams.A.name)}
      {side('B', teams.B.name)}
      {side(null, 'Jogadores')}
    </Stack>
  )
}

function explain({ isOpen, closesOn, canVote, hasVoted, ballots }: GameVoting) {
  const voters = ballots === 0 ? 'Ninguém votou.' : ballots === 1 ? '1 pessoa votou.' : `${ballots} pessoas votaram.`
  if (!isOpen) return `A votação fechou${closesOn ? ` em ${formatDate(closesOn)}, dia do jogo seguinte` : ''}. ${voters}`
  if (hasVoted) return `Você já votou, e o voto não pode ser mudado. ${voters}`
  if (!canVote) return `Só quem jogou pode votar. ${voters}`
  const deadline = closesOn ? `até a véspera do próximo jogo, em ${formatDate(closesOn)}` : 'até a véspera do próximo jogo'
  return `Você pode votar ${deadline}. O voto é secreto e não pode ser mudado. O resultado aparece depois que você votar.`
}

function Result({ result }: { result: VotingResult }) {
  const votes = (count: number) => `${count} ${count === 1 ? 'voto' : 'votos'}`
  return (
    <Stack direction="row" sx={{ mt: 0.5, gap: 1, flexWrap: 'wrap', alignItems: 'center' }}>
      <Typography fontSize={13} textColor="text.secondary">
        {result.average === null ? 'Sem estrelas' : `Média ${result.average.toLocaleString('pt-BR', { minimumFractionDigits: 1 })} (${votes(result.scores)})`}
      </Typography>
      {result.bestVotes > 0 && <Chip label={`${result.isBest ? 'Craque' : 'Para craque'}: ${votes(result.bestVotes)}`} color={result.isBest ? 'success' : 'neutral'} />}
      {result.worstVotes > 0 && <Chip label={`${result.isWorst ? 'Pereba' : 'Para pereba'}: ${votes(result.worstVotes)}`} color={result.isWorst ? 'error' : 'neutral'} />}
    </Stack>
  )
}
