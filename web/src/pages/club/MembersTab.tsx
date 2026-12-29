import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, Rating, SearchField, Select, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction } from '../../api/client'
import type { ClubMember, Person } from '../../api/types'
import { FormDrawer } from '../../components/SideDrawer'
import { Row, Rows, Section } from '../../components/Section'
import { matchesSearch } from '../../lib/search'
import { AddPlayerDrawer } from './AddPlayerDrawer'
import type { ClubTabProps } from './ClubPage'
import { MemberForm, RegularsForm } from './MemberForms'
import { MembersTable } from './MembersTable'

type Dialog =
  | { kind: 'add' | 'delete' | 'regulars' }
  | { kind: 'edit'; member: ClubMember }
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
  /** O que a diretoria faz com o membro, no pé da ficha dele. */
  function memberActions(member: ClubMember) {
    const { person, role, rating } = member
    if (!isBoard) return null
    const canRemove = person.id !== club.myId && role !== 'President' && (role === 'Member' || isPresident)
    return (
      <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'flex-end' }}>
        {rating !== null && <Box sx={{ mr: 'auto' }}><Typography fontSize={12} textColor="text.secondary">Nota da diretoria</Typography><Rating label="Nota da diretoria" hideLabel readOnly size="small" value={rating} /></Box>}
        {canRemove && <Button size="small" variant="text" textColor="error.main" aria-label={`Remover ${person.name}`} onClick={() => open({ kind: 'remove', person })}>Remover</Button>}
        {isPresident && role !== 'President' && person.hasAccount && (
          <Button size="small" variant="text" onClick={() => open({ kind: 'transfer', person })}>Passar presidência</Button>
        )}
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
        <Button size="small" variant="outlined" aria-label={`Editar ${person.name}`} onClick={() => open({ kind: 'edit', member })}>Editar</Button>
      </Stack>
    )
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
        description="Todos podem jogar os campeonatos do clube. Clique em um membro para ver a ficha. A média é a dos votos dos companheiros nas habilidades."
        actions={(
          <>
            {isBoard && <Button onClick={() => open({ kind: 'add' })}>Adicionar jogador</Button>}
            {isBoard && <Button variant="outlined" onClick={() => open({ kind: 'regulars' })}>Definir mensalistas</Button>}
            {!isPresident && <Button variant="text" textColor="error.main" onClick={() => { const mine = club.members.find((m) => m.person.id === club.myId); if (mine) open({ kind: 'remove', person: mine.person }) }}>Sair do clube</Button>}
            {isPresident && <Button variant="text" textColor="error.main" onClick={() => open({ kind: 'delete' })}>Excluir clube</Button>}
          </>
        )}
      >
        <Box sx={{ maxWidth: 400, mb: 2 }}>
          <SearchField label="Procurar membro" placeholder="Nome ou apelido" value={search} onChange={setSearch} clearable clearLabel="Limpar busca" />
        </Box>
        {shown.length === 0 && <Typography textColor="text.secondary">Ninguém com “{search.trim()}” no clube.</Typography>}
        {shown.length > 0 && <MembersTable club={club} members={shown} renderActions={(member) => memberActions(member)} />}
      </Section>

      {dialog?.kind === 'add' && <AddPlayerDrawer clubId={club.id} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'edit' && <MemberForm club={club} member={dialog.member} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'regulars' && <RegularsForm club={club} onClose={() => setDialog(null)} />}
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
          <Typography>Também sai das duplas e das equipes. Os jogos já disputados continuam na classificação. Quem voltar ao clube volta com o tipo, as posições e a nota de antes, mas a dupla precisa ser formada de novo.</Typography>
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
