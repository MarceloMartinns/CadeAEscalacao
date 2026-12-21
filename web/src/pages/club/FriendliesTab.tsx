import Box from '@mui/material/Box'
import { Button, Chip, Typography } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { Friendly } from '../../api/types'
import { Async } from '../../components/Async'
import { AttendanceButtons } from '../../components/AttendanceButtons'
import { ClubCrest } from '../../components/ClubAvatar'
import { Row, Rows, Section } from '../../components/Section'
import { formatDateTime } from '../../lib/format'
import { friendlyStatusLabel, modalityLabel, spotsText } from '../../lib/labels'
import { useBrand } from '../../theme/brand'
import type { ClubTabProps } from './ClubPage'
import { FriendlyDrawer } from './FriendlyDrawer'
import { FriendlyForm } from './FriendlyForm'

const isOpen = ({ status }: Friendly) => status === 'Proposed' || status === 'Scheduled'

/** Amistosos do clube: a diretoria abre, e os membros põem o nome na lista. */
export function FriendliesTab({ club, isBoard }: ClubTabProps) {
  const friendlies = useGet<Friendly[]>(`/api/clubs/${club.id}/friendlies`)
  const { run, pending } = useAction()
  const { soft, main } = useBrand()
  const [creating, setCreating] = useState(false)
  const [openId, setOpenId] = useState<string | null>(null)
  const opened = friendlies.data?.find((f) => f.id === openId)

  const answer = (friendly: Friendly, accept: boolean) =>
    void run(() => api.post(`/api/friendlies/${friendly.id}/answer`, { accept }), accept ? 'Amistoso aceito. Os membros já veem o aviso no Início.' : 'Amistoso recusado.')

  const row = (friendly: Friendly) => (
    <Row
      key={friendly.id}
      end={(
        <>
          {friendly.canAnswer && (
            <>
              <Button size="small" disabled={pending} aria-label={`Aceitar o amistoso contra ${friendly.opponentName}`} onClick={() => answer(friendly, true)}>Aceitar</Button>
              <Button size="small" variant="outlined" disabled={pending} aria-label={`Recusar o amistoso contra ${friendly.opponentName}`} onClick={() => answer(friendly, false)}>Recusar</Button>
            </>
          )}
          {friendly.canAttend && <AttendanceButtons clubId={club.id} friendlyId={friendly.id} opponentName={friendly.opponentName} isGoing={friendly.isGoing} />}
          {!friendly.canAnswer && <Button size="small" variant="text" aria-label={`Ver a lista do amistoso contra ${friendly.opponentName}`} onClick={() => setOpenId(friendly.id)}>Ver lista</Button>}
        </>
      )}
    >
      <ClubCrest name={friendly.opponentName} crestUrl={friendly.opponentCrestUrl} size={40} background={soft} text={main} />
      <Box sx={{ minWidth: 0 }}>
        <Typography fontWeight={600}>
          {friendly.status === 'Finished' ? `${club.profile.nickname} ${friendly.score} x ${friendly.opponentScore} ${friendly.opponentName}` : `Contra ${friendly.opponentName}`}
        </Typography>
        <Typography fontSize={14} textColor="text.secondary">
          {[formatDateTime(friendly.playsAt), modalityLabel[friendly.modality], friendly.location].filter(Boolean).join(' · ')}
        </Typography>
        <Box sx={{ mt: 0.5, display: 'flex', gap: 1, flexWrap: 'wrap' }}>
          {friendly.status !== 'Scheduled' && <Chip label={friendlyStatusLabel[friendly.status]} color={friendly.status === 'Proposed' ? 'info' : 'neutral'} />}
          {!friendly.canAnswer && <Chip label={spotsText(friendly.going.length, friendly.maxPlayers)} color="neutral" />}
          {friendly.isGoing && (friendly.waiting.some((p) => p.id === club.myId) ? <Chip label="Você está na suplência" color="info" /> : <Chip label="Seu nome está na lista" color="success" />)}
        </Box>
      </Box>
    </Row>
  )

  return (
    <>
      <Section title="Amistosos" icon="calendar" description="Jogos avulsos do clube, de qualquer modalidade. Os membros recebem um aviso no Início e põem o nome na lista." actions={isBoard && <Button onClick={() => setCreating(true)}>Abrir amistoso</Button>}>
        <Async query={friendlies}>
          {(list) => {
            // A API manda do mais recente para o mais antigo; os próximos ficam melhor na ordem em que acontecem.
            const next = list.filter(isOpen).reverse()
            return next.length === 0
              ? <EmptyState icon={<TemplateIcon name="calendar" size="inherit" />} message="Nenhum amistoso aberto" description={isBoard ? 'Abra um contra outro clube do sistema ou contra qualquer time.' : 'Quando a diretoria abrir um, ele aparece aqui e no seu Início.'} />
              : <Rows label="Amistosos" min={640}>{next.map(row)}</Rows>
          }}
        </Async>
      </Section>
      {friendlies.data?.some((f) => !isOpen(f)) && (
        <Section title="Anteriores" icon="clock"><Rows label="Amistosos anteriores" min={640}>{friendlies.data.filter((f) => !isOpen(f)).map(row)}</Rows></Section>
      )}
      {creating && <FriendlyForm club={club} onClose={() => setCreating(false)} />}
      {opened && <FriendlyDrawer club={club} friendly={opened} onClose={() => setOpenId(null)} />}
    </>
  )
}
