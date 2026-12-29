import Stack from '@mui/material/Stack'
import { Rating, Select, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction } from '../../api/client'
import type { ClubDetails, ClubMember, PlayerKind, Position } from '../../api/types'
import { FormDrawer } from '../../components/SideDrawer'
import { kindLabel, optionsOf, positionLabel } from '../../lib/labels'

/** Muda como o membro joga. Vale em todos os campeonatos individuais do clube. Monte só quando estiver aberto. */
export function MemberForm({ club, member, onClose }: { club: ClubDetails; member: ClubMember; onClose: () => void }) {
  const { run, pending } = useAction()
  const [kind, setKind] = useState(member.kind)
  const [positions, setPositions] = useState(member.positions)
  const [rating, setRating] = useState(member.rating)
  return (
    <FormDrawer
      title={`Editar ${member.person.name}`} submitLabel="Salvar" pending={pending} onClose={onClose}
      onSubmit={() => void run(() => api.put(`/api/clubs/${club.id}/members/${member.person.id}`, { kind, positions, rating }), 'Membro atualizado.').then((ok) => ok && onClose())}
    >
      <Select label="Tipo" helperText="Vale em todos os campeonatos individuais do clube." options={optionsOf(kindLabel)} value={kind} onChange={(value) => value && setKind(value as PlayerKind)} />
      <Select label="Posições" multiple value={positions} onChange={(value) => setPositions(value as Position[])} options={club.availablePositions.map((value) => ({ value, label: positionLabel[value] }))} />
      <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'center', gap: 2 }}>
        <Typography fontSize={14}>Nota geral (só a diretoria vê)</Typography>
        <Rating label="Nota geral" hideLabel value={rating} onChange={setRating} />
      </Stack>
    </FormDrawer>
  )
}

/** Marca todos os mensalistas de uma vez. Monte só quando estiver aberto. */
export function RegularsForm({ club, onClose }: { club: ClubDetails; onClose: () => void }) {
  const { run, pending } = useAction()
  const [personIds, setPersonIds] = useState(() => club.members.filter((m) => m.kind === 'Regular').map((m) => m.person.id))
  return (
    <FormDrawer
      title="Definir mensalistas" submitLabel="Salvar" pending={pending} onClose={onClose}
      onSubmit={() => void run(() => api.put(`/api/clubs/${club.id}/regulars`, { personIds }), 'Mensalistas atualizados.').then((ok) => ok && onClose())}
    >
      <Typography fontSize={14} textColor="text.secondary">O mensalista já entra na lista de cada jogo e participa do rodízio de quem escala.</Typography>
      <Select
        label="Mensalistas" multiple searchable value={personIds} onChange={setPersonIds} helperText="Quem você desmarcar vira suplente esporádico."
        options={club.members.map(({ person }) => ({ value: person.id, label: person.name }))}
      />
    </FormDrawer>
  )
}
