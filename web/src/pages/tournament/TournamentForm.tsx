import Box from '@mui/material/Box'
import { NumberField, RadioGroup, Select, Switch, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import type { Modality, Scoring, TournamentFormat, TournamentKind, TournamentSettings } from '../../api/types'
import { FormDrawer } from '../../components/SideDrawer'
import { PeriodFields, toPeriod, type PeriodDraft } from '../../components/PeriodFields'
import { ScoringFields } from '../../components/ScoringFields'
import { parseDate } from '../../lib/format'
import { formatLabel, hasDraws, modalityLabel, modalityOptions, optionsOf } from '../../lib/labels'

/** Pontos usuais de cada modalidade; a API usa os mesmos quando nada é informado. */
function defaultScoring(modality: Modality): Scoring {
  if (modality === 'Volleyball') return { win: 3, draw: 0, loss: 0, tieBreakWin: 2, tieBreakLoss: 1 }
  if (modality === 'Basketball') return { win: 2, draw: 0, loss: 1, tieBreakWin: null, tieBreakLoss: null }
  return { win: 3, draw: 1, loss: 0, tieBreakWin: null, tieBreakLoss: null }
}

type Draft = Omit<TournamentSettings, 'startsOn' | 'endsOn'>

const allModalities = Object.keys(modalityLabel) as Modality[]
const OTHER = 'other'

const newTournament = (modality: Modality): Draft => ({
  name: '', kind: 'Teams', modality, sport: null, allowsDraw: hasDraws(modality), isPublic: true, description: null,
  format: 'League', scoring: defaultScoring(modality), doubleRound: false, groupCount: 2, qualifiersPerGroup: 2,
})

const kindOptions = [
  { value: 'Teams', label: 'Equipes: cada uma tem um responsável, que monta o time' },
  { value: 'Individual', label: 'Um contra um: cada pessoa joga por si' },
  { value: 'Clubs', label: 'Clubes: a diretoria inscreve o clube inteiro' },
]
const visibilityOptions = [
  { value: 'public', label: 'Público: qualquer pessoa encontra e pede para entrar' },
  { value: 'private', label: 'Privado: só aparece para quem for convidado' },
]

/** O interno é de um clube: sempre por equipes e nas modalidades dele. Quem disputa e a modalidade não mudam depois de criado. */
interface Props {
  title: string
  submitLabel: string
  pending: boolean
  onClose: () => void
  onSubmit: (settings: TournamentSettings) => void
  initial?: TournamentSettings
  isInternal: boolean
  /** Modalidades do clube. No aberto, valem todas e também outro esporte. */
  modalities?: Modality[]
}

export function TournamentForm({ title, submitLabel, initial, isInternal, modalities = allModalities, pending, onClose, onSubmit }: Props) {
  const [form, setForm] = useState<Draft>(() => initial ?? newTournament(modalities[0]))
  const [dates, setDates] = useState<PeriodDraft>(() => initial
    ? { startsOn: parseDate(initial.startsOn), endsOn: parseDate(initial.endsOn) }
    : { startsOn: new Date(), endsOn: null })
  const period = toPeriod(dates)
  const set = (change: Partial<Draft>) => setForm((current) => ({ ...current, ...change }))
  const hasGroups = form.format === 'GroupsAndKnockout'
  const isOther = form.modality === null
  const setModality = (value: string) => set(value === OTHER
    ? { modality: null, sport: '', allowsDraw: false, scoring: { win: 3, draw: 1, loss: 0, tieBreakWin: null, tieBreakLoss: null } }
    : { modality: value as Modality, sport: null, allowsDraw: hasDraws(value as Modality), scoring: defaultScoring(value as Modality) })
  return (
    <FormDrawer
      title={title} submitLabel={submitLabel} pending={pending} disabled={!form.name.trim() || !period || (isOther && !form.sport?.trim())} onClose={onClose}
      onSubmit={() => period && onSubmit({ ...form, sport: form.sport?.trim() || null, description: form.description?.trim() || null, isPublic: form.isPublic && !isInternal, ...period })}
    >
      <TextField label="Nome do campeonato" required autoFocus value={form.name} onChange={(name) => set({ name })} maxLength={80} />
      {!isInternal && (
        <>
          {!initial && <RadioGroup label="Quem disputa" options={kindOptions} value={form.kind} onChange={(value) => set({ kind: value as TournamentKind })} />}
          <RadioGroup label="Quem encontra o campeonato" options={visibilityOptions} value={form.isPublic ? 'public' : 'private'} onChange={(value) => set({ isPublic: value === 'public' })} />
        </>
      )}
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
        <Select
          label="Modalidade" disabled={initial !== undefined} value={form.modality ?? OTHER} onChange={(value) => value && setModality(value)}
          options={[...modalityOptions(modalities), ...(isInternal ? [] : [{ value: OTHER, label: 'Outra' }])]}
        />
        {isOther && <TextField label="Esporte ou jogo" required disabled={initial !== undefined} value={form.sport ?? ''} onChange={(sport) => set({ sport })} maxLength={40} helperText="Ex.: Tênis, sinuca ou videogame." />}
        <Select label="Formato" options={optionsOf(formatLabel)} value={form.format} onChange={(value) => value && set({ format: value as TournamentFormat })} />
        <PeriodFields value={dates} onChange={setDates} />
      </Box>
      {hasGroups && (
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: '1fr 1fr' }}>
          <NumberField label="Grupos" min={2} max={16} value={form.groupCount} onChange={(value) => set({ groupCount: value ?? 2 })} />
          <NumberField label="Classificados por grupo" min={1} max={8} value={form.qualifiersPerGroup} onChange={(value) => set({ qualifiersPerGroup: value ?? 1 })} />
        </Box>
      )}
      {hasGroups && <Typography fontSize={14} textColor="text.secondary">São necessários pelo menos {form.groupCount * (form.qualifiersPerGroup + 1)} participantes.</Typography>}
      {isOther && <Switch label="Pode terminar empatado" checked={form.allowsDraw} onChange={(allowsDraw) => set({ allowsDraw })} />}
      {form.format !== 'Knockout' && (
        <>
          <Switch label="Turno e returno" checked={form.doubleRound} onChange={(doubleRound) => set({ doubleRound })} />
          <Typography component="h3" fontWeight={700}>Pontos</Typography>
          <ScoringFields allowsDraw={form.allowsDraw} value={form.scoring!} onChange={(scoring) => set({ scoring })} />
        </>
      )}
      <TextField label="Descrição" multiline minRows={3} value={form.description ?? ''} onChange={(description) => set({ description })} maxLength={1000} helperText="Opcional. Regras, local, premiação..." />
    </FormDrawer>
  )
}
