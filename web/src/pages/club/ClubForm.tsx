import Box from '@mui/material/Box'
import { ColorPicker, RadioGroup, Select, Switch, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import type { ClubContact, ClubDetails, ClubProfile, Modality } from '../../api/types'
import { ClubCrest } from '../../components/ClubAvatar'
import { FormDrawer } from '../../components/SideDrawer'
import { ImageField } from '../../components/ImageField'
import { HeroSurface } from '../../components/PageHero'
import { colorSwatches } from '../../lib/colors'
import { countryOptions } from '../../lib/countries'
import { shownImage, type ImageChange } from '../../lib/image'
import { modalityLabel, optionsOf } from '../../lib/labels'
import { clubBrand } from '../../theme/brand'

const newClub: ClubProfile = { name: '', nickname: '', colors: ['#166534'], country: 'BR', region: null, modalities: [], isPublic: true }
const noContact: ClubContact = { pixKey: null, contact: null, isContactHidden: false }
const colorLabels = ['Cor principal', 'Segunda cor', 'Terceira cor']
const visibilityOptions = [
  { value: 'public', label: 'Público: aparece na busca do menu Clubes' },
  { value: 'private', label: 'Privado: só os membros encontram o clube' },
]

export interface ClubChanges {
  profile: ClubProfile
  /** Só vem quando mudou. */
  contact?: ClubContact
  crest: ImageChange
  /** Só vem quando o presidente mudou a lista. */
  vicePresidentIds?: string[]
}

interface Props {
  title: string
  submitLabel: string
  /** Sem ele, é um clube novo. */
  club?: ClubDetails
  pending: boolean
  onClose: () => void
  onSubmit: (changes: ClubChanges) => void
}

/** Cria ou edita um clube. Os vices só aparecem na edição e para o presidente: um clube novo ainda não tem outros membros. */
export function ClubForm({ title, submitLabel, club, pending, onClose, onSubmit }: Props) {
  const crestUrl = club?.crestUrl ?? null
  const [form, setForm] = useState(club?.profile ?? newClub)
  const [contact, setContact] = useState(club?.contact ?? noContact)
  const [crest, setCrest] = useState<ImageChange>()
  const [vicePresidentIds, setVicePresidentIds] = useState<string[]>()
  const currentVices = (club?.members ?? []).filter(({ role }) => role === 'VicePresident').map(({ person }) => person.id)
  // Quem joga sem conta não consegue entrar para dirigir o clube; quem já é vice continua na lista.
  const candidates = (club?.members ?? []).filter(({ person, role }) => role === 'VicePresident' || (role === 'Member' && person.hasAccount))
  const set = (change: Partial<ClubProfile>) => setForm((current) => ({ ...current, ...change }))
  const isRepeated = (index: number) => form.colors.slice(0, index).includes(form.colors[index])
  const isComplete = form.name.trim() && form.nickname.trim() && form.modalities.length > 0 && !form.colors.some((_, index) => isRepeated(index))
  const name = form.name.trim() || 'Nome do clube'
  const { hero } = clubBrand(form.colors)

  /** Tirar a segunda cor faz a terceira tomar o lugar dela. */
  const setColor = (index: number, color: string | null) => {
    set({ colors: color ? Object.assign([...form.colors], { [index]: color }) : form.colors.filter((_, at) => at !== index) })
  }

  return (
    <FormDrawer
      title={title} submitLabel={submitLabel} pending={pending} disabled={!isComplete} onClose={onClose}
      onSubmit={() => {
        const next = { ...contact, pixKey: contact.pixKey?.trim() || null, contact: contact.contact?.trim() || null }
        const isChanged = JSON.stringify(next) !== JSON.stringify({ ...next, ...(club?.contact ?? noContact) })
        onSubmit({ profile: { ...form, region: form.region?.trim() || null }, contact: isChanged ? next : undefined, crest, vicePresidentIds })
      }}
    >
      <TextField label="Nome do clube" required autoFocus value={form.name} onChange={(value) => set({ name: value })} maxLength={80} />
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
        <TextField label="Apelido" required value={form.nickname} onChange={(nickname) => set({ nickname })} maxLength={40} helperText="Nome curto, usado no menu." />
        <Select
          label="Modalidades" required multiple options={optionsOf(modalityLabel)} value={form.modalities}
          onChange={(value) => set({ modalities: value as Modality[] })} helperText="Escolha uma ou mais."
        />
        <Select label="País" required searchable options={countryOptions} value={form.country} onChange={(country) => country && set({ country })} />
        <TextField label="Estado ou região" value={form.region ?? ''} onChange={(region) => set({ region })} maxLength={80} />
      </Box>
      <RadioGroup
        label="Quem encontra o clube" options={visibilityOptions} value={form.isPublic ? 'public' : 'private'}
        onChange={(value) => set({ isPublic: value === 'public' })}
      />
      <Typography component="h3" fontWeight={700}>Pagamento e contato</Typography>
      <TextField label="Chave Pix" value={contact.pixKey ?? ''} onChange={(pixKey) => setContact({ ...contact, pixKey })} maxLength={140} helperText="Opcional. Aparece para todos os membros, na aba Pagamentos." />
      <TextField label="Contato" value={contact.contact ?? ''} onChange={(text) => setContact({ ...contact, contact: text })} maxLength={140} helperText="Opcional. Telefone, WhatsApp ou e-mail de quem cuida do clube." />
      <Switch label="Não mostrar o contato aos membros" checked={contact.isContactHidden} onChange={(isContactHidden) => setContact({ ...contact, isContactHidden })} />
      {club?.myRole === 'President' && (
        <Select
          label="Vice-presidentes" multiple searchable value={vicePresidentIds ?? currentVices} onChange={setVicePresidentIds}
          options={candidates.map(({ person }) => ({ value: person.id, label: person.name }))} noOptionsText="Nenhum membro com conta"
          helperText="Quantos quiser, entre os membros com conta. Eles ajudam a dirigir o clube."
        />
      )}
      <ImageField
        label="Escudo" hint="PNG, JPG ou WebP. Fundo transparente fica melhor." removeLabel="Tirar escudo"
        hasCurrent={crestUrl !== null} value={crest} onChange={setCrest}
      />
      <Typography component="h3" fontWeight={700}>Cores</Typography>
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
        {colorLabels.slice(0, form.colors.length + 1).map((label, index) => (
          <ColorPicker
            key={label} label={label} required={index === 0} clearable={index > 0} swatches={colorSwatches}
            value={form.colors[index] ?? null} onChange={(color) => setColor(index, color)}
            error={isRepeated(index)} helperText={isRepeated(index) ? 'O clube já tem esta cor.' : index > 0 ? 'Opcional' : undefined}
          />
        ))}
      </Box>
      <HeroSurface hero={hero} sx={{ p: 2, display: 'flex', gap: 1.5, alignItems: 'center' }}>
        <ClubCrest name={name} crestUrl={shownImage(crest, crestUrl)} size={44} background={hero.text} text={hero.background} />
        <Box sx={{ minWidth: 0 }}>
          <Typography fontWeight={700}>{name}</Typography>
          <Typography fontSize={14}>Assim fica o topo das telas do clube.</Typography>
        </Box>
      </HeroSurface>
    </FormDrawer>
  )
}
