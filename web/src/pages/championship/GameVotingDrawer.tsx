import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Alert, Button, Chip, Drawer, Rating, Select, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { GameDaySummary, GameVoting, Side, VotingEntry, VotingResult } from '../../api/types'
import { Async } from '../../components/Async'
import { FormModal } from '../../components/FormModal'
import { PlayerButton, type ProfileScope } from '../../components/PlayerProfile'
import { formatDate, formatLongDate, formatResult } from '../../lib/format'
import { sideColor, surface } from '../../theme/tessera'

/** Quem jogou a partida e a votação dela: estrelas, craque e pereba. */
export function GameVotingDrawer({ game, scope, onClose }: { game: GameDaySummary; scope: ProfileScope; onClose: () => void }) {
  const query = useGet<GameVoting>(`/api/game-days/${game.id}/voting`)
  return (
    <Drawer open anchor="right" width={460} title={formatLongDate(game.date)} onClose={onClose}>
      <Stack sx={{ gap: 2 }}>
        <Typography textColor="text.secondary" fontSize={14}>
          Placar: <strong>{formatResult(game)}</strong>{game.coachName && <> · Professor: <strong>{game.coachName}</strong></>}
        </Typography>
        <Async query={query}>{(voting) => <Ballot key={game.id} gameId={game.id} scope={scope} voting={voting} />}</Async>
      </Stack>
    </Drawer>
  )
}

const nameOf = (entry: VotingEntry) => entry.person?.name ?? 'Goleiro de aluguel'

function Ballot({ gameId, scope, voting }: { gameId: string; scope: ProfileScope; voting: GameVoting }) {
  const { run, pending } = useAction()
  const [confirming, setConfirming] = useState(false)
  const [scores, setScores] = useState<Record<string, number | null>>({})
  const [best, setBest] = useState('')
  const [worst, setWorst] = useState('')
  const isVoting = voting.canVote && !voting.hasVoted
  const chosen = (id: string | null) => voting.entries.filter((e) => e.id === id).map(nameOf)[0] ?? 'sem voto'
  const given = Object.entries(scores).flatMap(([entryId, score]) => (score ? [{ entryId, score }] : []))
  const candidates = (excluded: string) => [
    { value: '', label: 'Sem voto' },
    ...voting.entries.filter((e) => e.id !== voting.myEntryId && e.id !== excluded).map((e) => ({ value: e.id, label: nameOf(e) })),
  ]

  const side = (value: Side | null, title: string) => {
    const players = voting.entries.filter((e) => e.side === value)
    return players.length > 0 && (
      <Box component="section">
        <Typography component="h3" fontSize={15} fontWeight={700} textColor={value ? sideColor[value] : undefined}>{title}</Typography>
        <Box component="ul" aria-label={title} sx={{ listStyle: 'none', m: 0, p: 0 }}>
          {players.map((entry) => (
            <Box component="li" key={entry.id} sx={{ py: 1, borderBottom: `1px solid ${surface.line}` }}>
              <Stack direction="row" sx={{ gap: 1, minHeight: 28, alignItems: 'center', justifyContent: 'space-between' }}>
                {entry.person
                  ? <PlayerButton scope={scope} person={entry.person}><Typography component="span" fontWeight={600} fontSize={15}>{nameOf(entry)}</Typography></PlayerButton>
                  : <Typography fontWeight={600} fontSize={15}>{nameOf(entry)}</Typography>}
                {entry.id === voting.myEntryId ? <Chip label="você" color="neutral" /> : isVoting ? (
                  <Rating label={`Estrelas para ${nameOf(entry)}`} hideLabel value={scores[entry.id] ?? null} onChange={(score) => setScores({ ...scores, [entry.id]: score })} />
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
    <>
      <Stack sx={{ gap: 2 }}>
        <Alert severity="info">{explain(voting)}</Alert>
        {voting.hasVoted && <Typography fontSize={14}>Seu craque: <strong>{chosen(voting.myBestEntryId)}</strong> · Seu pereba: <strong>{chosen(voting.myWorstEntryId)}</strong></Typography>}
        {isVoting && (
          <>
            <Select label="Craque da partida" searchable value={best} onChange={(id) => setBest(id ?? '')} options={candidates(worst)} />
            <Select label="Pereba da partida" searchable value={worst} onChange={(id) => setWorst(id ?? '')} options={candidates(best)} />
          </>
        )}
        {side('A', 'Time A')}
        {side('B', 'Time B')}
        {side(null, 'Jogadores')}
        {isVoting && (
          <Box sx={{ position: 'sticky', bottom: -16, py: 2, bgcolor: 'background.paper', zIndex: 1 }}>
            <Button fullWidth disabled={given.length === 0 && !best && !worst} onClick={() => setConfirming(true)}>Votar</Button>
          </Box>
        )}
      </Stack>
      {confirming && (
        <FormModal
          title="Confirmar voto" submitLabel="Confirmar voto" pending={pending} onClose={() => setConfirming(false)}
          onSubmit={() => void run(() => api.post(`/api/game-days/${gameId}/ballot`, { scores: given, bestEntryId: best || null, worstEntryId: worst || null }), 'Voto salvo.').then((ok) => ok && setConfirming(false))}
        >
          <Typography>Depois de confirmar, não dá para mudar nem completar o voto.</Typography>
          <Typography>Craque: <strong>{chosen(best)}</strong><br />Pereba: <strong>{chosen(worst)}</strong><br />Estrelas: <strong>{given.length} de {voting.entries.length - 1} jogadores</strong></Typography>
        </FormModal>
      )}
    </>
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
