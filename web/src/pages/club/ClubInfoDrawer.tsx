import Box from '@mui/material/Box'
import { Button, Chip, Typography } from '@tessera-ts/assets'
import type { ReactNode } from 'react'
import type { ClubDetails } from '../../api/types'
import { CopyText } from '../../components/CopyText'
import { ReportImage } from '../../components/ReportImage'
import { Row, Rows } from '../../components/Section'
import { SideDrawer } from '../../components/SideDrawer'
import { roleLabel } from '../../lib/labels'

/** Pix, contato e quem dirige o clube, para qualquer membro. */
export function ClubInfoDrawer({ club, onClose }: { club: ClubDetails; onClose: () => void }) {
  const { pixKey, contact, isContactHidden } = club.contact
  const isBoard = club.myRole !== 'Member'
  const board = club.members.filter(({ role }) => role !== 'Member')
  const missing = (text: string) => <Typography textColor="text.secondary">{text}{isBoard && ' Preencha em "Editar clube".'}</Typography>
  return (
    <SideDrawer title="Informações do clube" onClose={onClose} footer={<Button variant="text" onClick={onClose}>Fechar</Button>}>
      <Block title="Pix para pagamento">{pixKey ? <CopyText name="Pix" value={pixKey} /> : missing('Nenhum Pix cadastrado.')}</Block>
      {/* Para o membro, a API não manda o contato escondido nem diz que ele existe. */}
      <Block title="Contato">
        {contact ? <CopyText name="Contato" value={contact} /> : missing('Nenhum contato informado.')}
        {contact && isContactHidden && <Typography fontSize={13} textColor="text.secondary">Escondido dos membros: só a diretoria vê.</Typography>}
      </Block>
      <Block title="Diretoria">
        <Rows label="Diretoria" min={720}>
          {board.map(({ person, role }) => <Row key={person.id} person={person} end={<Chip label={roleLabel[role]} />}><Typography fontWeight={600}>{person.name}</Typography></Row>)}
        </Rows>
      </Block>
      {!isBoard && <ReportImage clubId={club.id} name={club.profile.name} imageUrl={club.crestUrl} />}
    </SideDrawer>
  )
}

function Block({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Box component="section">
      <Box sx={{ mb: 1 }}><Typography component="h3" fontSize={16} fontWeight={700}>{title}</Typography></Box>
      {children}
    </Box>
  )
}
