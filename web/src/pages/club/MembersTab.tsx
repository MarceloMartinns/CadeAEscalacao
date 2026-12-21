import { Button, Chip, Select, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction } from '../../api/client'
import type { Person } from '../../api/types'
import { FormModal } from '../../components/FormModal'
import { Row, Rows, Section } from '../../components/Section'
import { roleLabel } from '../../lib/labels'
import type { ClubTabProps } from './ClubPage'

type Dialog =
  | { kind: 'add' | 'rename' | 'delete' }
  | { kind: 'remove' | 'transfer'; person: Person }
  | { kind: 'approve'; person: Person; requestId: string }

export function MembersTab({ club, isBoard }: ClubTabProps) {
  const navigate = useNavigate()
  const { run, pending } = useAction()
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const [text, setText] = useState('')
  const [existingId, setExistingId] = useState<string | null>(null)
  const isPresident = club.myRole === 'President'
  const url = `/api/clubs/${club.id}`
  const guests = club.members.filter((m) => !m.person.hasAccount)

  function open(next: Dialog) {
    setText(next.kind === 'rename' ? club.name : '')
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
                person={person.name}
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

      <Section
        title={`Membros (${club.members.length})`}
        icon="groups"
        actions={isBoard && (
          <>
            <Button onClick={() => open({ kind: 'add' })}>Adicionar jogador sem conta</Button>
            <Button variant="outlined" onClick={() => open({ kind: 'rename' })}>Renomear clube</Button>
            {isPresident && <Button variant="text" textColor="error.main" onClick={() => open({ kind: 'delete' })}>Excluir clube</Button>}
          </>
        )}
      >
        <Rows label="Membros">
          {club.members.map(({ person, role }) => {
            const isMe = person.id === club.myId
            const canRemove = role !== 'President' && (isMe || (isBoard && (role === 'Member' || isPresident)))
            return (
              <Row
                key={person.id}
                person={person.name}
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

      {dialog?.kind === 'add' && (
        <FormModal {...form} title="Adicionar jogador sem conta" submitLabel="Adicionar" disabled={!text.trim()} onSubmit={() => void submit(() => api.post(`${url}/members`, { name: text }), 'Jogador adicionado.')}>
          <Typography fontSize={14} textColor="text.secondary">Se a pessoa criar uma conta depois, você liga os dois registros ao aprovar o pedido dela.</Typography>
          <TextField label="Apelido" required autoFocus value={text} onChange={setText} maxLength={40} />
        </FormModal>
      )}
      {dialog?.kind === 'rename' && (
        <FormModal {...form} title="Renomear clube" submitLabel="Salvar" disabled={!text.trim()} onSubmit={() => void submit(() => api.put(url, { name: text }), 'Nome alterado.')}>
          <TextField label="Nome do clube" required autoFocus value={text} onChange={setText} maxLength={80} />
        </FormModal>
      )}
      {dialog?.kind === 'delete' && (
        <FormModal
          {...form} danger title="Excluir clube" submitLabel="Excluir para sempre" disabled={text !== club.name}
          onSubmit={() => void run(async () => {
            await api.delete(url)
            navigate('/clubes')
          }, 'Clube excluído.')}
        >
          <Typography>Campeonatos, jogos e classificações do clube serão apagados. Não dá para desfazer.</Typography>
          <TextField label={`Digite "${club.name}" para confirmar`} value={text} onChange={setText} />
        </FormModal>
      )}
      {dialog?.kind === 'remove' && (
        <FormModal
          {...form} danger title={dialog.person.id === club.myId ? 'Sair do clube' : `Remover ${dialog.person.name}`} submitLabel={dialog.person.id === club.myId ? 'Sair' : 'Remover'}
          onSubmit={() => void submit(() => api.delete(`${url}/members/${dialog.person.id}`), dialog.person.id === club.myId ? 'Você saiu do clube.' : 'Membro removido.')}
        >
          <Typography>Também sai dos elencos, das duplas e das equipes. Os jogos já disputados continuam na classificação.</Typography>
        </FormModal>
      )}
      {dialog?.kind === 'transfer' && (
        <FormModal {...form} danger title="Passar a presidência" submitLabel={`Passar para ${dialog.person.name}`} onSubmit={() => void submit(() => api.put(`${url}/president`, { personId: dialog.person.id }), 'Presidência transferida.')}>
          <Typography>{dialog.person.name} passa a ter todos os poderes no clube, e você vira vice-presidente.</Typography>
        </FormModal>
      )}
      {dialog?.kind === 'approve' && (
        <FormModal
          {...form} title={`Aprovar ${dialog.person.name}`} submitLabel={existingId ? 'Aprovar e ligar histórico' : 'Aprovar como novo membro'}
          onSubmit={() => void submit(() => api.post(`${url}/join-requests/${dialog.requestId}/approve`, { existingPersonId: existingId }), 'Pedido aprovado.')}
        >
          <Typography fontSize={14} textColor="text.secondary">Se a pessoa já joga no clube, escolha o registro dela. Jogos, dupla e pontos passam para a conta, e isso não dá para desfazer.</Typography>
          <Select
            label="Já joga no clube como" placeholder="Não, é alguém novo" searchable value={existingId ?? 'novo'} onChange={(value) => setExistingId(value === 'novo' ? null : value)}
            options={[{ value: 'novo', label: 'Não, é alguém novo' }, ...guests.map(({ person }) => ({ value: person.id, label: person.name }))]}
          />
        </FormModal>
      )}
    </>
  )
}
