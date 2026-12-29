import Box from '@mui/material/Box'
import { Avatar, Button, IconButton, SearchField, Select, Skeleton, TextField, Typography } from '@tessera-ts/assets'
import { TemplateIcon } from '@tessera-ts/templates'
import { useState, type ReactNode } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { Person, PlayerKind } from '../../api/types'
import { useNotify } from '../../components/notify'
import { kindLabel, optionsOf } from '../../lib/labels'
import { useBrand } from '../../theme/brand'
import { FormDrawer, SideDrawer } from '../../components/SideDrawer'

type Kind = 'guest' | 'account'

/** Quem a diretoria já convidou com o painel aberto, e se a pessoa entrou na hora. */
interface Sent { person: Person; joined: boolean }

/** Põe alguém no clube: cria um jogador sem conta ou convida quem já tem conta, que aceita no Início. */
export function AddPlayerDrawer({ clubId, onClose }: { clubId: string; onClose: () => void }) {
  const { run, pending } = useAction()
  const [kind, setKind] = useState<Kind>('guest')
  const [nickname, setNickname] = useState('')
  const [playsAs, setPlaysAs] = useState<PlayerKind>('OccasionalSubstitute')

  const kindField = (
    <Select
      label="Tipo de jogador" value={kind} onChange={(value) => value && setKind(value as Kind)}
      options={[{ value: 'guest', label: 'Jogador sem conta' }, { value: 'account', label: 'Jogador com conta' }]}
    />
  )

  if (kind === 'account') {
    return (
      <SideDrawer title="Adicionar jogador" onClose={onClose} footer={<Button onClick={onClose}>Concluir</Button>}>
        {kindField}
        <InviteSearch clubId={clubId} onWithoutAccount={(text) => { setNickname(text); setKind('guest') }} />
      </SideDrawer>
    )
  }

  return (
    <FormDrawer
      title="Adicionar jogador" submitLabel="Adicionar" pending={pending} disabled={!nickname.trim()} onClose={onClose}
      onSubmit={() => void run(() => api.post(`/api/clubs/${clubId}/members`, { name: nickname.trim(), kind: playsAs }), 'Jogador adicionado.').then((ok) => ok && onClose())}
    >
      {kindField}
      <Typography fontSize={14} textColor="text.secondary">Se a pessoa criar uma conta depois, você liga os dois registros ao aprovar o pedido dela.</Typography>
      <TextField label="Apelido" required autoFocus value={nickname} onChange={setNickname} maxLength={40} />
      <Select label="Joga como" options={optionsOf(kindLabel)} value={playsAs} onChange={(value) => value && setPlaysAs(value as PlayerKind)} />
    </FormDrawer>
  )
}

/** Busca por e-mail ou apelido: cada resultado é um cartão com o "+" para convidar na hora. */
function InviteSearch({ clubId, onWithoutAccount }: { clubId: string; onWithoutAccount: (text: string) => void }) {
  const { run, pending } = useAction()
  const notify = useNotify()
  const { surface } = useBrand()
  const [search, setSearch] = useState('')
  const [sent, setSent] = useState<Sent[]>([])
  const text = search.trim()
  const found = useGet<Person[]>(text.length >= 2 ? `/api/clubs/${clubId}/people?text=${encodeURIComponent(text)}` : null)

  const invite = (person: Person) => {
    let joined = false
    void run(async () => { joined = (await api.post<{ joined: boolean }>(`/api/clubs/${clubId}/invitations`, { personId: person.id })).joined }).then((ok) => {
      if (!ok) return
      // Quem foi convidado some da busca; fica aqui embaixo para a diretoria ver que deu certo.
      setSent((list) => [{ person, joined }, ...list])
      notify('success', joined ? `${person.name} já tinha pedido para entrar e agora é do clube.` : `Convite enviado. ${person.name} vai ver o aviso no Início.`)
    })
  }

  const card = (person: Person, end: ReactNode) => (
    <Box
      component="li" key={person.id}
      sx={{ display: 'flex', alignItems: 'center', gap: 1.5, p: 1.5, borderRadius: 3, border: '1px solid', borderColor: surface.line, bgcolor: surface.soft }}
    >
      <Avatar name={person.name} src={person.photoUrl ?? undefined} size={44} fontSize={16} decorative />
      <Box sx={{ flex: 1, minWidth: 0 }}>
        <Typography fontWeight={700}>{person.name}</Typography>
        {person.fullName && <Typography fontSize={14} textColor="text.secondary">{person.fullName}</Typography>}
      </Box>
      {end}
    </Box>
  )
  const cards = (label: string, children: ReactNode) => (
    <Box component="ul" aria-label={label} sx={{ listStyle: 'none', m: 0, p: 0, display: 'grid', gap: 1 }}>{children}</Box>
  )

  let results: ReactNode
  if (text.length < 2) {
    results = <Typography textColor="text.secondary">Digite pelo menos 2 letras do apelido ou do nome, ou o e-mail completo.</Typography>
  } else if (!found.data) {
    results = <Skeleton variant="rounded" height={56} />
  } else if (found.data.length === 0) {
    results = (
      <Box>
        <Typography textColor="text.secondary">Ninguém com conta encontrado com “{text}”. Confira o e-mail, que precisa estar completo.</Typography>
        <Box sx={{ mt: 1 }}><Button size="small" variant="outlined" onClick={() => onWithoutAccount(text.includes('@') ? '' : text)}>Adicionar como jogador sem conta</Button></Box>
      </Box>
    )
  } else {
    results = (
      cards('Jogadores encontrados', found.data.map((person) => card(person, (
        <IconButton variant="filled" icon={<TemplateIcon name="add" size="inherit" />} label={`Convidar ${person.name}`} showLabelAsTitle disabled={pending} onClick={() => invite(person)} />
      ))))
    )
  }

  return (
    <>
      <SearchField
        label="E-mail ou apelido" placeholder="Ex.: Herb ou nome@exemplo.com" autoFocus fullWidth width="100%" value={search} onChange={setSearch}
        clearable clearLabel="Limpar busca" helperText="A pessoa recebe o convite no Início e decide se entra."
      />
      {results}
      {sent.length > 0 && (
        <Box component="section">
          <Box sx={{ mb: 1 }}><Typography component="h3" fontWeight={700}>Convidados agora</Typography></Box>
          {cards('Convidados agora', sent.map(({ person, joined }) => card(person, (
              <Box sx={{ display: 'flex', alignItems: 'center', gap: 0.5, color: 'success.main' }}>
                <TemplateIcon name="check" size="small" />
                <Typography fontSize={14} fontWeight={600} textColor="success.main">{joined ? 'Entrou no clube' : 'Convite enviado'}</Typography>
              </Box>
            ))))}
        </Box>
      )}
    </>
  )
}
