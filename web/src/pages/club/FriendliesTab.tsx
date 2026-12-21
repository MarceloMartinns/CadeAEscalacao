import { Button, Chip, NumberField, RadioGroup, Select, TextField, Typography } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { ClubSummary, Friendly, Team } from '../../api/types'
import { Async } from '../../components/Async'
import { FormModal } from '../../components/FormModal'
import { Row, Rows, Section } from '../../components/Section'
import { formatDateTime } from '../../lib/format'
import { friendlyStatusLabel, modalityLabel, scoreUnit } from '../../lib/labels'
import type { ClubTabProps } from './ClubPage'
import { TeamColor } from './TeamsTab'

type OpponentKind = 'unregistered' | 'same' | 'other'

export function FriendliesTab({ club, isBoard }: ClubTabProps) {
  const friendlies = useGet<Friendly[]>(`/api/clubs/${club.id}/friendlies`)
  const teams = useGet<Team[]>(`/api/clubs/${club.id}/teams`).data ?? []
  const { run, pending } = useAction()
  const [creating, setCreating] = useState(false)
  const [result, setResult] = useState<{ friendly: Friendly; score: number | null; opponentScore: number | null } | null>(null)

  return (
    <Section title="Amistosos" icon="calendar" description="Jogos avulsos das equipes do clube." actions={isBoard && <Button disabled={teams.length === 0} onClick={() => setCreating(true)}>Marcar amistoso</Button>}>
      <Async query={friendlies}>
        {(list) => list.length === 0 ? <EmptyState icon={<TemplateIcon name="calendar" size="inherit" />} message="Nenhum amistoso marcado" description={isBoard && teams.length === 0 ? 'Crie uma equipe na aba Equipes para marcar amistosos.' : undefined} /> : (
          <Rows label="Amistosos">
            {list.map((friendly) => (
              <Row
                key={friendly.id}
                end={(
                  <>
                    {friendly.canAnswer && (
                      <>
                        <Button size="small" disabled={pending} onClick={() => void run(() => api.post(`/api/friendlies/${friendly.id}/answer`, { accept: true }), 'Amistoso aceito.')}>Aceitar</Button>
                        <Button size="small" variant="outlined" disabled={pending} onClick={() => void run(() => api.post(`/api/friendlies/${friendly.id}/answer`, { accept: false }), 'Amistoso recusado.')}>Recusar</Button>
                      </>
                    )}
                    {friendly.canManage && (friendly.status === 'Scheduled' || friendly.status === 'Finished') && (
                      <Button size="small" variant="outlined" onClick={() => setResult({ friendly, score: friendly.score, opponentScore: friendly.opponentScore })}>
                        {friendly.status === 'Finished' ? 'Corrigir placar' : 'Lançar placar'}
                      </Button>
                    )}
                    {friendly.canManage && (friendly.status === 'Scheduled' || friendly.status === 'Proposed') && (
                      <Button size="small" variant="text" textColor="error.main" disabled={pending} onClick={() => void run(() => api.post(`/api/friendlies/${friendly.id}/cancel`), 'Amistoso cancelado.')}>Cancelar jogo</Button>
                    )}
                  </>
                )}
              >
                <TeamColor color={friendly.team.color} />
                <Typography fontWeight={600}>
                  {friendly.team.name} {friendly.status === 'Finished' ? `${friendly.score} x ${friendly.opponentScore}` : 'x'} {friendly.opponentName}
                </Typography>
                <Typography fontSize={14} textColor="text.secondary">
                  {[formatDateTime(friendly.playsAt), modalityLabel[friendly.modality], friendly.location].filter(Boolean).join(' · ')}
                </Typography>
                <Chip label={friendlyStatusLabel[friendly.status]} color={friendly.status === 'Scheduled' ? 'success' : friendly.status === 'Proposed' ? 'info' : 'neutral'} />
              </Row>
            ))}
          </Rows>
        )}
      </Async>
      {creating && <NewFriendly clubId={club.id} teams={teams} onClose={() => setCreating(false)} />}
      {result && (
        <FormModal
          title="Placar do amistoso" submitLabel="Salvar placar" pending={pending} disabled={result.score === null || result.opponentScore === null} onClose={() => setResult(null)}
          onSubmit={() => void run(() => api.put(`/api/friendlies/${result.friendly.id}/result`, { score: result.score, opponentScore: result.opponentScore }), 'Placar salvo.').then((ok) => ok && setResult(null))}
        >
          <NumberField label={`${result.friendly.team.name} (${scoreUnit[result.friendly.modality]})`} min={0} max={300} value={result.score} onChange={(score) => setResult({ ...result, score })} />
          <NumberField label={`${result.friendly.opponentName} (${scoreUnit[result.friendly.modality]})`} min={0} max={300} value={result.opponentScore} onChange={(opponentScore) => setResult({ ...result, opponentScore })} />
        </FormModal>
      )}
    </Section>
  )
}

function NewFriendly({ clubId, teams, onClose }: { clubId: string; teams: Team[]; onClose: () => void }) {
  const { run, pending } = useAction()
  const [teamId, setTeamId] = useState(teams[0].id)
  const [kind, setKind] = useState<OpponentKind>('unregistered')
  const [opponentName, setOpponentName] = useState('')
  const [opponentTeamId, setOpponentTeamId] = useState<string | null>(null)
  const [search, setSearch] = useState('')
  const [clubChoice, setClubChoice] = useState<string | null>(null)
  const [playsAt, setPlaysAt] = useState('')
  const [location, setLocation] = useState('')
  const team = teams.find((t) => t.id === teamId)!
  const found = useGet<ClubSummary[]>(kind === 'other' && search.trim().length >= 2 ? `/api/clubs/search?text=${encodeURIComponent(search.trim())}` : null).data ?? []
  const otherTeams = useGet<Team[]>(kind === 'other' && clubChoice ? `/api/clubs/${clubChoice}/teams` : null).data ?? []
  const opponents = (kind === 'same' ? teams : otherTeams).filter((t) => t.id !== teamId && t.modality === team.modality)
  const hasOpponent = kind === 'unregistered' ? opponentName.trim() : opponentTeamId

  return (
    <FormModal
      title="Marcar amistoso" submitLabel="Marcar" pending={pending} disabled={!hasOpponent || !playsAt} onClose={onClose}
      onSubmit={() => void run(() => api.post('/api/friendlies', {
        teamId,
        opponentTeamId: kind === 'unregistered' ? null : opponentTeamId,
        opponentName: kind === 'unregistered' ? opponentName : null,
        playsAt: new Date(playsAt).toISOString(),
        location: location.trim() || null,
      }), kind === 'other' ? 'Convite enviado para o outro clube.' : 'Amistoso marcado.').then((ok) => ok && onClose())}
    >
      <Select label="Nossa equipe" options={teams.map((t) => ({ value: t.id, label: `${t.name} (${modalityLabel[t.modality]})` }))} value={teamId} onChange={(value) => { if (value) { setTeamId(value); setOpponentTeamId(null) } }} />
      <RadioGroup
        label="Adversário" value={kind} onChange={(value) => { setKind(value as OpponentKind); setOpponentTeamId(null) }}
        options={[{ value: 'unregistered', label: 'Clube sem cadastro' }, { value: 'same', label: 'Outra equipe do nosso clube' }, { value: 'other', label: 'Clube cadastrado' }]}
      />
      {kind === 'unregistered' && <TextField label="Nome do adversário" required value={opponentName} onChange={setOpponentName} maxLength={80} />}
      {kind === 'other' && (
        <>
          <TextField label="Procurar clube" value={search} onChange={setSearch} helperText="Digite pelo menos 2 letras. O outro clube precisa aceitar." />
          <Select label="Clube" options={found.filter((c) => c.id !== clubId).map((c) => ({ value: c.id, label: c.name }))} value={clubChoice} onChange={(value) => { setClubChoice(value); setOpponentTeamId(null) }} noOptionsText="Nenhum clube encontrado" />
        </>
      )}
      {kind !== 'unregistered' && (
        <Select label="Equipe adversária" options={opponents.map((t) => ({ value: t.id, label: t.name }))} value={opponentTeamId} onChange={setOpponentTeamId} noOptionsText={`Nenhuma equipe de ${modalityLabel[team.modality]}`} />
      )}
      <TextField label="Data e hora" type="datetime-local" required value={playsAt} onChange={setPlaysAt} />
      <TextField label="Local" value={location} onChange={setLocation} maxLength={200} />
    </FormModal>
  )
}
