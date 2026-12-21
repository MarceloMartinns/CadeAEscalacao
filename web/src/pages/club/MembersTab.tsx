import Box from '@mui/material/Box'
import { Button, Chip, SearchField, Select, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction } from '../../api/client'
import type { Person } from '../../api/types'
import { FormDrawer } from '../../components/SideDrawer'
import { Row, Rows, Section } from '../../components/Section'
import { roleLabel } from '../../lib/labels'
import { matchesSearch } from '../../lib/search'
import { AddPlayerDrawer } from './AddPlayerDrawer'
import type { ClubTabProps } from './ClubPage'

type Dialog =
  | { kind: 'add' | 'delete' }
  | { kind: 'remove' | 'transfer'; person: Person }
  | { kind: 'approve'; person: Person; requestId: string }

export function MembersTab({ club, isBoard }: ClubTabProps) {
  const navigate = useNavigate()
  const { run, pending } = useAction()
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const [text, setText] = useState('')
  const [existingId, setExistingId] = useState<string | null>(null)
  const [search, setSearch] = useState('')
  const shown = club.members.filter(({ person }) => matchesSearch(search, person.name, person.fullName))
  const isPresident = club.myRole === 'President'
  const url = `/api/clubs/${club.id}`
  const guests = club.members.filter((m) => !m.person.hasAccount)

  function open(next: Dialog) {
    setText('')
    setExistingId(null)
    setDialog(next)
  }
  const submit = async (action: () => Promise<unknown>, message: string) => {
    if (await run(action, message)) setDialog(null)
  }
  const form = { pending, onClose: () => setDialog(null) }

  return (
    <>
      {club.joinRequests.length > 0 && (
        <Section title="Pedidos para entrar" icon="bell" description="Aprove quem joga no clube.">
          <Rows label="Pedidos para entrar">
            {club.joinRequests.map(({ id, person }) => (
              <Row
                key={id}
                person={person}
                end={(
                  <>
                    <Button size="small" onClick={() => open({ kind: 'approve', person, requestId: id })}>Aprovar</Button>
                    <Button size="small" variant="outlined" disabled={pending} onClick={() => void run(() => api.delete(`${url}/join-requests/${id}`), 'Pedido recusado.')}>Recusar</Button>
                  </>
                )}
              >
                <Typography fontWeight={600}>{person.name}</Typography>
                <Typography fontSize={14} textColor="text.secondary">{person.fullName}</Typography>
              </Row>
            ))}
          </Rows>
        </Section>
      )}

      {club.invitations.length > 0 && (
        <Section title="Convites enviados" icon="clock" description="Esperando a pessoa aceitar no Início dela.">
          <Rows label="Convites enviados">
            {club.invitations.map(({ id, person }) => (
              <Row
                key={id} person={person}
                end={<Button size="small" variant="text" textColor="error.main" disabled={pending} aria-label={`Cancelar o convite de ${person.name}`} onClick={() => void run(() => api.delete(`${url}/invitations/${id}`), 'Convite cancelado.')}>Cancelar convite</Button>}
              >
                <Typography fontWeight={600}>{person.name}</Typography>
                {person.fullName && <Typography fontSize={14} textColor="text.secondary">{person.fullName}</Typography>}
              </Row>
            ))}
          </Rows>
        </Section>
      )}

      <Section
        title={`Membros (${club.members.length})`}
        icon="groups"
        actions={isBoard && (
          <>
            <Button onClick={() => open({ kind: 'add' })}>Adicionar jogador</Button>
            {isPresident && <Button variant="text" textColor="error.main" onClick={() => open({ kind: 'delete' })}>Excluir clube</Button>}
          </>
        )}
      >
        {/* O navegador põe outro "x" nos campos de busca; fica só o do Tessera. */}
        <Box sx={{ maxWidth: 400, mb: 1, '& input::-webkit-search-cancel-button': { display: 'none' } }}>
          <SearchField label="Procurar membro" placeholder="Nome ou apelido" value={search} onChange={setSearch} onSearch={setSearch} clearable clearLabel="Limpar busca" />
        </Box>
        {shown.length === 0 && <Typography textColor="text.secondary">Ninguém com “{search.trim()}” no clube.</Typography>}
        <Rows label="Membros">
          {shown.map(({ person, role }) => {
            const isMe = person.id === club.myId
            const canRemove = role !== 'President' && (isMe || (isBoard && (role === 'Member' || isPresident)))
            return (
              <Row
                key={person.id}
                person={person}
                end={(
                  <>
                    {isPresident && (role === 'VicePresident' || (role === 'Member' && person.hasAccount)) && (
                      <Button
                        size="small" variant="outlined" disabled={pending}
                        onClick={() => void run(
                          () => api.put(`${url}/members/${person.id}/vice-president`, { isVicePresident: role === 'Member' }),
                          role === 'Member' ? `${person.name} agora é vice.` : `${person.name} deixou de ser vice.`,
                        )}
                      >
                        {role === 'Member' ? 'Eleger vice' : 'Remover vice'}
                      </Button>
                    )}
                    {isPresident && role !== 'President' && person.hasAccount && (
                      <Button size="small" variant="text" onClick={() => open({ kind: 'transfer', person })}>Passar presidência</Button>
                    )}
                    {canRemove && (
                      <Button size="small" variant="text" textColor="error.main" onClick={() => open({ kind: 'remove', person })}>{isMe ? 'Sair do clube' : 'Remover'}</Button>
                    )}
                  </>
                )}
              >
                <Typography fontWeight={600}>{person.name}</Typography>
                {person.fullName && <Typography fontSize={14} textColor="text.secondary">{person.fullName}</Typography>}
                {role !== 'Member' && <Chip label={roleLabel[role]} color="success" />}
                {!person.hasAccount && <Chip label="Sem conta" color="neutral" />}
              </Row>
            )
          })}
        </Rows>
      </Section>

      {dialog?.kind === 'add' && <AddPlayerDrawer clubId={club.id} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'delete' && (
        <FormDrawer
          {...form} danger title="Excluir clube" submitLabel="Excluir para sempre" disabled={text !== club.profile.name}
          onSubmit={() => void run(async () => {
            await api.delete(url)
            navigate('/clubes')
          }, 'Clube excluído.')}
        >
          <Typography>Campeonatos, jogos e classificações do clube serão apagados. Não dá para desfazer.</Typography>
          <TextField label={`Digite "${club.profile.name}" para confirmar`} value={text} onChange={setText} />
        </FormDrawer>
      )}
      {dialog?.kind === 'remove' && (
        <FormDrawer
          {...form} danger title={dialog.person.id === club.myId ? 'Sair do clube' : `Remover ${dialog.person.name}`} submitLabel={dialog.person.id === club.myId ? 'Sair' : 'Remover'}
          onSubmit={() => void submit(() => api.delete(`${url}/members/${dialog.person.id}`), dialog.person.id === club.myId ? 'Você saiu do clube.' : 'Membro removido.')}
        >
          <Typography>Também sai dos elencos, das duplas e das equipes. Os jogos já disputados continuam na classificação, e quem voltar ao clube volta aos elencos como estava.</Typography>
        </FormDrawer>
      )}
      {dialog?.kind === 'transfer' && (
        <FormDrawer {...form} danger title="Passar a presidência" submitLabel={`Passar para ${dialog.person.name}`} onSubmit={() => void submit(() => api.put(`${url}/president`, { personId: dialog.person.id }), 'Presidência transferida.')}>
          <Typography>{dialog.person.name} passa a ter todos os poderes no clube, e você vira vice-presidente.</Typography>
        </FormDrawer>
      )}
      {dialog?.kind === 'approve' && (
        <FormDrawer
          {...form} title={`Aprovar ${dialog.person.name}`} submitLabel={existingId ? 'Aprovar e ligar histórico' : 'Aprovar como novo membro'}
          onSubmit={() => void submit(() => api.post(`${url}/join-requests/${dialog.requestId}/approve`, { existingPersonId: existingId }), 'Pedido aprovado.')}
        >
          <Typography fontSize={14} textColor="text.secondary">Se a pessoa já joga no clube, escolha o registro dela. Jogos, dupla e pontos passam para a conta, e isso não dá para desfazer.</Typography>
          <Select
            label="Já joga no clube como" placeholder="Não, é alguém novo" searchable value={existingId ?? 'novo'} onChange={(value) => setExistingId(value === 'novo' ? null : value)}
            options={[{ value: 'novo', label: 'Não, é alguém novo' }, ...guests.map(({ person }) => ({ value: person.id, label: person.name }))]}
          />
        </FormDrawer>
      )}
    </>
  )
}
