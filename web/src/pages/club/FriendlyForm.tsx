import Box from '@mui/material/Box'
import { DatePicker, NumberField, RadioGroup, Select, TextField } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { ClubDetails, ClubSummary, Friendly, Modality } from '../../api/types'
import { FormDrawer } from '../../components/SideDrawer'
import { modalityLabel, modalityOptions } from '../../lib/labels'

const ALL_MODALITIES = Object.keys(modalityLabel) as Modality[]
const twoDigits = (value: number) => String(value).padStart(2, '0')

/** Junta o dia e a hora escolhidos, no fuso de quem preenche. Nulo enquanto faltar um deles. */
function toInstant(date: Date | null, time: string) {
  if (!date || Number.isNaN(date.getTime()) || !time) return null
  const [hours, minutes] = time.split(':').map(Number)
  return new Date(date.getFullYear(), date.getMonth(), date.getDate(), hours, minutes).toISOString()
}

/** Abre um amistoso ou edita os dados de um. Na edição, o clube adversário não muda. */
export function FriendlyForm({ club, friendly, onClose }: { club: ClubDetails; friendly?: Friendly; onClose: () => void }) {
  const { run, pending } = useAction()
  const [initial] = useState(() => (friendly ? new Date(friendly.playsAt) : null))
  const [kind, setKind] = useState<'registered' | 'unregistered'>(friendly && !friendly.opponentClubId ? 'unregistered' : 'registered')
  const [opponentName, setOpponentName] = useState(friendly?.opponentClubId ? '' : friendly?.opponentName ?? '')
  const [opponentClubId, setOpponentClubId] = useState<string | null>(friendly?.opponentClubId ?? null)
  const [search, setSearch] = useState('')
  const [modality, setModality] = useState<Modality>(friendly?.modality ?? club.profile.modalities[0])
  const [date, setDate] = useState(initial)
  const [time, setTime] = useState(initial ? `${twoDigits(initial.getHours())}:${twoDigits(initial.getMinutes())}` : '')
  const [location, setLocation] = useState(friendly?.location ?? '')
  const [maxPlayers, setMaxPlayers] = useState<number | null>(friendly?.maxPlayers ?? null)
  const text = search.trim()
  const found = useGet<ClubSummary[]>(!friendly && kind === 'registered' && text.length >= 2 ? `/api/clubs/search?text=${encodeURIComponent(text)}` : null).data ?? []
  const playsAt = toInstant(date, time)
  const isRegistered = kind === 'registered'

  return (
    <FormDrawer
      title={friendly ? 'Editar amistoso' : 'Abrir amistoso'} submitLabel={friendly ? 'Salvar' : 'Abrir amistoso'} pending={pending}
      disabled={!playsAt || (isRegistered ? !opponentClubId : !opponentName.trim())} onClose={onClose}
      onSubmit={() => {
        const body = {
          opponentClubId: isRegistered ? opponentClubId : null, opponentName: isRegistered ? null : opponentName.trim(),
          modality, playsAt, location: location.trim() || null, maxPlayers,
        }
        void run(
          () => (friendly ? api.put(`/api/friendlies/${friendly.id}`, body) : api.post(`/api/clubs/${club.id}/friendlies`, body)),
          friendly ? 'Amistoso salvo.' : isRegistered ? 'Amistoso aberto. Falta o outro clube aceitar.' : 'Amistoso aberto. Os membros já veem o aviso no Início.',
        ).then((ok) => ok && onClose())
      }}
    >
      {!friendly && (
        <RadioGroup
          label="Adversário" value={kind} onChange={(value) => setKind(value as typeof kind)}
          options={[{ value: 'registered', label: 'Clube que está no sistema' }, { value: 'unregistered', label: 'Outro time, só pelo nome' }]}
        />
      )}
      {!isRegistered && <TextField label="Nome do adversário" required value={opponentName} onChange={setOpponentName} maxLength={80} />}
      {isRegistered && (friendly ? <TextField label="Adversário" value={friendly.opponentName} disabled helperText="Se mudar a data, o local ou a modalidade, o clube precisa aceitar de novo." /> : (
        <>
          <TextField label="Procurar clube" value={search} onChange={(value) => { setSearch(value); setOpponentClubId(null) }} helperText="Digite pelo menos 2 letras. A diretoria do outro clube precisa aceitar." />
          <Select
            label="Clube adversário" required value={opponentClubId} onChange={setOpponentClubId} noOptionsText="Nenhum clube encontrado"
            options={found.filter((c) => c.id !== club.id).map((c) => ({ value: c.id, label: c.profile.name }))}
          />
        </>
      ))}
      <Select label="Modalidade" value={modality} options={modalityOptions(ALL_MODALITIES)} helperText="Pode ser diferente das que o clube pratica." onChange={(value) => value && setModality(value as Modality)} />
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
        <DatePicker label="Data" required value={date} onChange={setDate} />
        <TextField label="Horário" type="time" required value={time} onChange={setTime} />
      </Box>
      <TextField label="Local" value={location} onChange={setLocation} maxLength={200} />
      <NumberField label="Máximo de jogadores" min={1} max={200} value={maxPlayers} onChange={setMaxPlayers} helperText="Vagas de cada clube. Em branco, a lista fica livre. Quem passar do limite espera na suplência." />
    </FormDrawer>
  )
}
