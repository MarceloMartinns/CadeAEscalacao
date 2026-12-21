import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, Card, Select, TextField, Typography } from '@tessera-ts/assets'
import { EmptyState } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { Modality, Team } from '../../api/types'
import { Async } from '../../components/Async'
import { FormModal } from '../../components/FormModal'
import { CardGrid, Section } from '../../components/Section'
import { modalityLabel, optionsOf } from '../../lib/labels'
import { surface } from '../../theme/tessera'
import type { ClubTabProps } from './ClubPage'

const COLORS = [
  ['#6D28D9', 'Roxo'], ['#15803D', 'Verde'], ['#1D4ED8', 'Azul'], ['#B91C1C', 'Vermelho'], ['#C2410C', 'Laranja'],
  ['#CA8A04', 'Amarelo'], ['#111111', 'Preto'], ['#F3F4F6', 'Branco'], ['#6B7280', 'Cinza'], ['#DB2777', 'Rosa'],
].map(([value, label]) => ({ value, label }))

/** Bolinha com a cor da camisa; o nome da equipe ao lado já diz qual é. */
export function TeamColor({ color }: { color: string }) {
  return <Box component="span" aria-hidden sx={{ display: 'inline-block', width: 14, height: 14, flexShrink: 0, borderRadius: '50%', bgcolor: color, border: '1px solid rgba(0,0,0,.35)' }} />
}

type Draft = Pick<Team, 'name' | 'modality' | 'color' | 'playerIds'> & { id?: string }

export function TeamsTab({ club, isBoard }: ClubTabProps) {
  const teams = useGet<Team[]>(`/api/clubs/${club.id}/teams`)
  const { run, pending } = useAction()
  const [draft, setDraft] = useState<Draft | null>(null)
  const set = (change: Partial<Draft>) => setDraft((current) => current && { ...current, ...change })
  const nameOf = new Map(club.members.map(({ person }) => [person.id, person.name]))

  return (
    <Section
      title="Equipes"
      icon="groups"
      description="Para campeonatos por equipe e amistosos. Duas equipes do clube podem se enfrentar."
      actions={isBoard && <Button onClick={() => setDraft({ name: '', modality: 'Futsal', color: COLORS[0].value, playerIds: [] })}>Criar equipe</Button>}
    >
      <Async query={teams}>
        {(list) => list.length === 0 ? <EmptyState icon="person" message="Nenhuma equipe ainda" description={isBoard ? 'Crie a primeira para jogar campeonatos e amistosos.' : undefined} /> : (
          <CardGrid>
            {list.map((team) => (
              <Card
                key={team.id} padding={16} backgroundColor={surface.soft} title={team.name} subtitle={modalityLabel[team.modality]} titleLevel={3} avatar={<TeamColor color={team.color} />}
                headerAction={isBoard && <Button size="small" variant="text" aria-label={`Editar ${team.name}`} onClick={() => setDraft(team)}>Editar</Button>}
              >
                <Typography fontSize={14} textColor="text.secondary">
                  {team.playerIds.length === 0 ? 'Sem jogadores.' : team.playerIds.map((id) => nameOf.get(id)).join(', ')}
                </Typography>
              </Card>
            ))}
          </CardGrid>
        )}
      </Async>
      {draft && (
        <FormModal
          title={draft.id ? 'Editar equipe' : 'Criar equipe'} submitLabel="Salvar" pending={pending} disabled={!draft.name.trim()} onClose={() => setDraft(null)}
          onSubmit={() => {
            const body = { name: draft.name, modality: draft.modality, color: draft.color, playerIds: draft.playerIds }
            void run(() => draft.id ? api.put(`/api/teams/${draft.id}`, body) : api.post(`/api/clubs/${club.id}/teams`, body), 'Equipe salva.').then((ok) => ok && setDraft(null))
          }}
        >
          <TextField label="Nome da equipe" required autoFocus value={draft.name} onChange={(name) => set({ name })} maxLength={80} />
          <Select label="Modalidade" disabled={Boolean(draft.id)} options={optionsOf(modalityLabel)} value={draft.modality} onChange={(value) => value && set({ modality: value as Modality })} />
          <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center' }}>
            <Select label="Cor da camisa" options={COLORS} value={draft.color} onChange={(value) => value && set({ color: value })} />
            <TeamColor color={draft.color} />
          </Stack>
          <Select label="Jogadores" multiple searchable options={club.members.map(({ person }) => ({ value: person.id, label: person.name }))} value={draft.playerIds} onChange={(playerIds) => set({ playerIds })} />
        </FormModal>
      )}
    </Section>
  )
}
