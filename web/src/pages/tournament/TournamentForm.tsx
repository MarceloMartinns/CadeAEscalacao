import Box from '@mui/material/Box'
import { NumberField, Select, Switch, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import type { Modality, Scoring, TournamentFormat, TournamentSettings } from '../../api/types'
import { FormModal } from '../../components/FormModal'
import { PeriodFields, toPeriod, type PeriodDraft } from '../../components/PeriodFields'
import { ScoringFields } from '../../components/ScoringFields'
import { parseDate } from '../../lib/format'
import { formatLabel, modalityLabel, optionsOf } from '../../lib/labels'

/** Pontos usuais de cada modalidade; a API usa os mesmos quando nada é informado. */
function defaultScoring(modality: Modality): Scoring {
  if (modality === 'Volleyball') return { win: 3, draw: 0, loss: 0, tieBreakWin: 2, tieBreakLoss: 1 }
  if (modality === 'Basketball') return { win: 2, draw: 0, loss: 1, tieBreakWin: null, tieBreakLoss: null }
  return { win: 3, draw: 1, loss: 0, tieBreakWin: null, tieBreakLoss: null }
}

type Draft = Omit<TournamentSettings, 'startsOn' | 'endsOn'>

const newTournament: Draft = {
  name: '', modality: 'Futsal', format: 'League', scoring: defaultScoring('Futsal'), doubleRound: false, groupCount: 2, qualifiersPerGroup: 2,
}

interface Props {
  title: string
  submitLabel: string
  /** Sem ele, é um campeonato novo. */
  initial?: TournamentSettings
  pending: boolean
  onClose: () => void
  onSubmit: (settings: TournamentSettings) => void
}

export function TournamentForm({ title, submitLabel, initial, pending, onClose, onSubmit }: Props) {
  const [form, setForm] = useState<Draft>(initial ?? newTournament)
  const [dates, setDates] = useState<PeriodDraft>(() => initial
    ? { startsOn: parseDate(initial.startsOn), endsOn: parseDate(initial.endsOn) }
    : { startsOn: new Date(), endsOn: null })
  const period = toPeriod(dates)
  const set = (change: Partial<Draft>) => setForm((current) => ({ ...current, ...change }))
  const hasGroups = form.format === 'GroupsAndKnockout'
  return (
    <FormModal title={title} submitLabel={submitLabel} pending={pending} disabled={!form.name.trim() || !period} onClose={onClose} onSubmit={() => period && onSubmit({ ...form, ...period })}>
      <TextField label="Nome do campeonato" required autoFocus value={form.name} onChange={(name) => set({ name })} maxLength={80} />
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
      <Select label="Modalidade" disabled={initial !== undefined} options={optionsOf(modalityLabel)} value={form.modality} onChange={(value) => value && set({ modality: value as Modality, scoring: defaultScoring(value as Modality) })} />
      <Select label="Formato" options={optionsOf(formatLabel)} value={form.format} onChange={(value) => value && set({ format: value as TournamentFormat })} />
        <PeriodFields value={dates} onChange={setDates} />
      </Box>
      {hasGroups && (
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: '1fr 1fr' }}>
          <NumberField label="Grupos" min={2} max={16} value={form.groupCount} onChange={(value) => set({ groupCount: value ?? 2 })} />
          <NumberField label="Classificados por grupo" min={1} max={8} value={form.qualifiersPerGroup} onChange={(value) => set({ qualifiersPerGroup: value ?? 1 })} />
        </Box>
      )}
      {hasGroups && <Typography fontSize={14} textColor="text.secondary">São necessárias pelo menos {form.groupCount * (form.qualifiersPerGroup + 1)} equipes.</Typography>}
      {form.format !== 'Knockout' && (
        <>
          <Switch label="Turno e returno" checked={form.doubleRound} onChange={(doubleRound) => set({ doubleRound })} />
          <Typography component="h3" fontWeight={700}>Pontos</Typography>
          <ScoringFields modality={form.modality} value={form.scoring!} onChange={(scoring) => set({ scoring })} />
        </>
      )}
    </FormModal>
  )
}
