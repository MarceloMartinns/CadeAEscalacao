import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, NumberField, Select, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction } from '../../api/client'
import type { ClubDetails, Friendly, Person } from '../../api/types'
import { AttendanceButtons } from '../../components/AttendanceButtons'
import { GuestField } from '../../components/GuestField'
import { ReportImage } from '../../components/ReportImage'
import { FormDrawer, SideDrawer } from '../../components/SideDrawer'
import { Row, Rows } from '../../components/Section'
import { formatDateTime } from '../../lib/format'
import { modalityLabel, scoreUnit } from '../../lib/labels'
import { FriendlyForm } from './FriendlyForm'

/** Lista de quem vai ao amistoso. A diretoria também põe e tira nomes, edita, lança o placar e cancela. */
export function FriendlyDrawer({ club, friendly, onClose }: { club: ClubDetails; friendly: Friendly; onClose: () => void }) {
  const { run, pending } = useAction()
  const [dialog, setDialog] = useState<'add' | 'edit' | 'result' | 'cancel' | null>(null)
  const [personIds, setPersonIds] = useState<string[]>([])
  const [score, setScore] = useState(friendly.score)
  const [opponentScore, setOpponentScore] = useState(friendly.opponentScore)
  const { going, waiting, notGoing, maxPlayers, canManage, canManageList, status, opponentName } = friendly
  const isOpen = status === 'Proposed' || status === 'Scheduled'
  const listed = new Set([...going, ...waiting].map((p) => p.id))
  const attendanceUrl = `/api/clubs/${club.id}/friendlies/${friendly.id}/attendance`
  const close = () => setDialog(null)
  const submit = (action: () => Promise<unknown>, message: string) => void run(action, message).then((ok) => ok && close())
  const unit = scoreUnit[friendly.modality]

  const list = (title: string, people: Person[], empty?: string) => (people.length > 0 || empty) && (
    <Box component="section">
      <Box sx={{ mb: 1 }}><Typography component="h3" fontWeight={700}>{title}</Typography></Box>
      {people.length === 0 ? <Typography textColor="text.secondary">{empty}</Typography> : (
        <Rows label={title}>
          {people.map((person, index) => (
            <Row key={person.id} person={person} end={canManageList && (
              <Button size="small" variant="text" textColor="error.main" disabled={pending} aria-label={`Tirar ${person.name} da lista`} onClick={() => void run(() => api.put(attendanceUrl, { isGoing: false, personIds: [person.id] }), `${person.name} saiu da lista.`)}>Tirar</Button>
            )}>
              <Typography textColor="text.secondary" width={28}>{index + 1}.</Typography>
              <Typography fontWeight={person.id === club.myId ? 700 : 600}>{person.name}{person.id === club.myId && ' (você)'}</Typography>
            </Row>
          ))}
        </Rows>
      )}
    </Box>
  )

  return (
    <SideDrawer title={`${club.profile.name} x ${opponentName}`} onClose={onClose}>
      <Typography textColor="text.secondary">
        {[formatDateTime(friendly.playsAt), modalityLabel[friendly.modality], friendly.location].filter(Boolean).join(' · ')}
      </Typography>
      {friendly.canAttend && (
        <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>
          <AttendanceButtons clubId={club.id} friendlyId={friendly.id} opponentName={opponentName} isGoing={friendly.isGoing} />
        </Stack>
      )}
      {(canManage || canManageList) && (
        <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>
          {canManageList && <Button size="small" variant="outlined" onClick={() => { setPersonIds([]); setDialog('add') }}>Colocar jogadores</Button>}
          {canManage && isOpen && <Button size="small" variant="outlined" onClick={() => setDialog('edit')}>Editar</Button>}
          {canManage && (status === 'Scheduled' || status === 'Finished') && <Button size="small" variant="outlined" onClick={() => setDialog('result')}>{status === 'Finished' ? 'Corrigir placar' : 'Lançar placar'}</Button>}
          {canManage && isOpen && <Button size="small" variant="text" textColor="error.main" onClick={() => setDialog('cancel')}>Cancelar amistoso</Button>}
        </Stack>
      )}
      {list(maxPlayers === null ? `Vão jogar (${going.length})` : `Vão jogar (${going.length} de ${maxPlayers})`, going, 'Ninguém na lista.')}
      {list('Suplência', waiting)}
      {notGoing.length > 0 && <Typography textColor="text.secondary">Não vão: {notGoing.map((p) => p.name).join(', ')}.</Typography>}

      <ReportImage clubId={friendly.opponentClubId} name={opponentName} imageUrl={friendly.opponentCrestUrl} />

      {dialog === 'add' && (
        <FormDrawer title="Colocar jogadores na lista" submitLabel={personIds.length > 1 ? `Colocar ${personIds.length} na lista` : 'Colocar na lista'} pending={pending} disabled={personIds.length === 0} onClose={close} onSubmit={() => submit(() => api.put(attendanceUrl, { isGoing: true, personIds }), personIds.length > 1 ? `${personIds.length} nomes colocados na lista.` : 'Nome colocado na lista.')}>
          <Select label="Membros do clube" multiple searchable helperText="Marque quantos quiser. Eles entram na ordem em que você marcar." value={personIds} onChange={setPersonIds} options={club.members.filter((m) => !listed.has(m.person.id)).map((m) => ({ value: m.person.id, label: m.person.name }))} />
          <GuestField clubId={club.id} onCreated={(id) => setPersonIds((ids) => [...ids, id])} />
        </FormDrawer>
      )}
      {dialog === 'edit' && <FriendlyForm club={club} friendly={friendly} onClose={close} />}
      {dialog === 'result' && (
        <FormDrawer title="Placar do amistoso" submitLabel="Salvar placar" pending={pending} disabled={score === null || opponentScore === null} onClose={close} onSubmit={() => submit(() => api.put(`/api/friendlies/${friendly.id}/result`, { score, opponentScore }), 'Placar salvo.')}>
          <NumberField label={`${club.profile.name} (${unit})`} min={0} max={300} value={score} onChange={setScore} />
          <NumberField label={`${opponentName} (${unit})`} min={0} max={300} value={opponentScore} onChange={setOpponentScore} />
        </FormDrawer>
      )}
      {dialog === 'cancel' && (
        <FormDrawer danger title="Cancelar o amistoso" submitLabel="Cancelar amistoso" pending={pending} onClose={close} onSubmit={() => submit(() => api.post(`/api/friendlies/${friendly.id}/cancel`), 'Amistoso cancelado.')}>
          <Typography>A lista é encerrada e o aviso some do Início dos membros. Não dá para desfazer.</Typography>
        </FormDrawer>
      )}
    </SideDrawer>
  )
}
