import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, Chip, ColorPicker, NumberField, Select, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { Entrant, Me, TournamentDetails } from '../../api/types'
import { SearchPicker } from '../../components/SearchPicker'
import { FormDrawer } from '../../components/SideDrawer'
import { colorSwatches } from '../../lib/colors'

interface Props {
  tournament: TournamentDetails
  /** Equipe que está sendo editada. */
  team?: Entrant
  /** Inscrevo a minha equipe, e viro o responsável. Sem isso, o organizador coloca uma equipe. */
  isMine?: boolean
  onClose: () => void
}

interface Named { id: string; name: string }

/** Nome, cor e jogadores de uma equipe. No campeonato interno, só membros; no aberto, pessoas com conta ou só o nome. */
export function TeamForm({ tournament, team, isMine = false, onClose }: Props) {
  const { run, pending } = useAction()
  const me = useGet<Me>('/api/me').data
  const [name, setName] = useState(team?.status === 'Invited' ? '' : team?.name ?? '')
  const [color, setColor] = useState<string | null>(team?.color ?? null)
  const [people, setPeople] = useState<Named[]>(() => {
    if (isMine && me?.personId) return [{ id: me.personId, name: me.profile?.nickname ?? me.profile?.firstName ?? 'Você' }]
    return team?.players.flatMap((p) => p.person ? [{ id: p.person.id, name: p.name }] : []) ?? []
  })
  const [guests, setGuests] = useState(() => team?.players.flatMap((p) => p.person ? [] : [p.name]) ?? [])
  const isEdit = team !== undefined && !isMine
  const url = `/api/tournaments/${tournament.id}`
  // Cada pessoa joga por uma equipe só.
  const teamOf = new Map(tournament.entrants.filter((e) => e.id !== team?.id).flatMap((e) => e.players.flatMap((p) => p.person ? [[p.person.id, e.name] as const] : [])))

  const submit = () => {
    const sheet = { name: name.trim(), color, personIds: people.map((p) => p.id), guestNames: guests }
    const [action, message] = isMine
      ? [() => api.post(`${url}/entry`, { team: sheet }), team || tournament.isOrganizer ? 'Equipe inscrita.' : 'Pedido enviado para os organizadores.'] as const
      : isEdit
        ? [() => api.put(`${url}/entrants/${team.id}`, sheet), 'Equipe salva.'] as const
        : [() => api.post(`${url}/entrants`, { team: sheet }), 'Equipe criada.'] as const
    void run(action, message).then((ok) => ok && onClose())
  }

  return (
    <FormDrawer title={isEdit ? 'Editar equipe' : isMine ? 'Inscrever minha equipe' : 'Criar equipe'} submitLabel={isEdit ? 'Salvar' : isMine ? 'Inscrever' : 'Criar equipe'} pending={pending} disabled={!name.trim() || !color} onClose={onClose} onSubmit={submit}>
      <TextField label="Nome da equipe" required autoFocus value={name} onChange={setName} maxLength={40} helperText={tournament.club ? 'Ex.: Titulares, Reservas ou Mais de 40.' : undefined} />
      <ColorPicker label="Cor da equipe" required swatches={colorSwatches} value={color} onChange={setColor} />
      {tournament.club
        ? <Members tournament={tournament} teamOf={teamOf} value={people.map((p) => p.id)} onChange={(ids) => setPeople(ids.map((id) => ({ id, name: '' })))} />
        : <OpenPlayers people={people} guests={guests} taken={[...teamOf.keys()]} setPeople={setPeople} setGuests={setGuests} />}
    </FormDrawer>
  )
}

/** Membros do clube, com um atalho para marcar todos de uma faixa de idade. */
function Members({ tournament, teamOf, value, onChange }: { tournament: TournamentDetails; teamOf: Map<string, string>; value: string[]; onChange: (ids: string[]) => void }) {
  const [from, setFrom] = useState<number | null>(null)
  const [to, setTo] = useState<number | null>(null)
  const free = tournament.candidates.filter((c) => !teamOf.has(c.person.id))
  const inRange = free.filter(({ age }) => age !== null && (from !== null || to !== null) && age >= (from ?? 0) && age <= (to ?? 200))
  const withoutAge = free.filter((c) => c.age === null).length
  return (
    <>
      <Select
        label="Jogadores" multiple searchable value={value} onChange={onChange} noOptionsText="Ninguém com esse nome"
        options={tournament.candidates.map(({ person, age }) => ({
          value: person.id, disabled: teamOf.has(person.id),
          label: [person.name, age !== null && `${age} anos`, teamOf.get(person.id)].filter(Boolean).join(' · '),
        }))}
      />
      <Typography component="h3" fontWeight={700}>Marcar por idade</Typography>
      <Box role="group" aria-label="Faixa de idade" sx={{ display: 'grid', gap: 2, gridTemplateColumns: '1fr 1fr' }}>
        <NumberField label="De" unit="anos" min={0} max={120} value={from} onChange={setFrom} />
        <NumberField label="Até" unit="anos" min={0} max={120} value={to} onChange={setTo} />
      </Box>
      <Box>
        <Button variant="outlined" disabled={inRange.length === 0} onClick={() => onChange([...new Set([...value, ...inRange.map((c) => c.person.id)])])}>
          {inRange.length === 0 ? 'Marcar jogadores' : inRange.length === 1 ? 'Marcar 1 jogador' : `Marcar ${inRange.length} jogadores`}
        </Button>
      </Box>
      <Typography fontSize={14} textColor="text.secondary">
        Quem já está em outra equipe não entra.{withoutAge > 0 && ` ${withoutAge} sem idade no cadastro: marque pela lista.`}
      </Typography>
    </>
  )
}

function OpenPlayers({ people, guests, taken, setPeople, setGuests }: {
  people: Named[]; guests: string[]; taken: string[]; setPeople: (people: Named[]) => void; setGuests: (guests: string[]) => void
}) {
  const [guest, setGuest] = useState('')
  const guestName = guest.trim()
  const canAdd = guestName !== '' && !guests.some((g) => g.toLowerCase() === guestName.toLowerCase())
  const add = () => {
    if (!canAdd) return
    setGuests([...guests, guestName])
    setGuest('')
  }
  return (
    <>
      <Typography component="h3" fontWeight={700}>Jogadores ({people.length + guests.length})</Typography>
      {people.length + guests.length > 0 && (
        <Stack component="ul" aria-label="Jogadores da equipe" direction="row" sx={{ listStyle: 'none', m: 0, p: 0, gap: 1, flexWrap: 'wrap' }}>
          {people.map((p) => <li key={p.id}><Chip label={p.name} color="success" onDelete={() => setPeople(people.filter((x) => x.id !== p.id))} deleteLabel={`Tirar ${p.name}`} /></li>)}
          {guests.map((g) => <li key={g}><Chip label={g} color="neutral" onDelete={() => setGuests(guests.filter((x) => x !== g))} deleteLabel={`Tirar ${g}`} /></li>)}
        </Stack>
      )}
      <SearchPicker source="people" label="Procurar jogador com conta" action="Adicionar" excluded={[...people.map((p) => p.id), ...taken]} onPick={({ id, name }) => setPeople([...people, { id, name }])} />
      <Stack direction="row" sx={{ gap: 1, alignItems: 'flex-start' }}>
        <TextField
          label="Jogador sem conta" value={guest} onChange={setGuest} maxLength={40} fullWidth helperText="Entra só com o nome."
          // Enter põe o jogador em vez de enviar o painel.
          onKeyDown={(event) => { if (event.key === 'Enter') { event.preventDefault(); add() } }}
        />
        <Box sx={{ mt: 1, flexShrink: 0 }}><Button variant="outlined" disabled={!canAdd} onClick={add}>Adicionar</Button></Box>
      </Stack>
    </>
  )
}
