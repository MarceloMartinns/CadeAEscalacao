import Box from '@mui/material/Box'
import { NumberField, Select, Switch, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import type { ChampionshipSettings, DayOfWeek, Modality, NewChampionship, SubstituteOrder, SubstitutePolicy } from '../../api/types'
import { FormModal } from '../../components/FormModal'
import { PeriodFields, toPeriod, type PeriodDraft } from '../../components/PeriodFields'
import { ScoringFields } from '../../components/ScoringFields'
import { dayLabel, defaultPlayers, modalityLabel, optionsOf, substituteOrderLabel } from '../../lib/labels'

const newChampionship: ChampionshipSettings = {
  name: '', modality: 'Futsal', playersPerSide: 5, matchDay: 'Sunday', startTime: null, location: null,
  scoring: { win: 3, draw: 1, loss: 0, tieBreakWin: null, tieBreakLoss: null },
  substitutes: { order: 'SignUp', fixedFirst: true, recentGames: 10 },
}

/** "Temporada 2026" ou, quando vira o ano, "Temporada 2026/2027". */
function seasonName({ startsOn, endsOn }: { startsOn: string; endsOn: string }) {
  const years = new Set([startsOn.slice(0, 4), endsOn.slice(0, 4)])
  return `Temporada ${[...years].join('/')}`
}

/** Na criação pede também o início e o fim, que formam a primeira temporada. */
type Props = { title: string; submitLabel: string; pending: boolean; onClose: () => void } & (
  | { initial: ChampionshipSettings; onSave: (settings: ChampionshipSettings) => void; onCreate?: never }
  | { initial?: never; onSave?: never; onCreate: (championship: NewChampionship) => void }
)

export function ChampionshipForm({ title, submitLabel, initial, pending, onClose, onSave, onCreate }: Props) {
  const [form, setForm] = useState(initial ?? newChampionship)
  const [dates, setDates] = useState<PeriodDraft>(() => ({ startsOn: new Date(), endsOn: null }))
  const period = toPeriod(dates)
  const set = (change: Partial<ChampionshipSettings>) => setForm((current) => ({ ...current, ...change }))
  const setSubstitutes = (change: Partial<SubstitutePolicy>) => set({ substitutes: { ...form.substitutes, ...change } })
  return (
    <FormModal title={title} submitLabel={submitLabel} pending={pending} disabled={!form.name.trim() || (onCreate !== undefined && !period)} onClose={onClose} onSubmit={() => {
      if (onSave) onSave(form)
      else if (period) onCreate({ settings: form, season: { name: seasonName(period), ...period } })
    }}>
      <TextField label="Nome do campeonato" required autoFocus value={form.name} onChange={(name) => set({ name })} maxLength={80} />
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
        <Select
          label="Modalidade" disabled={onSave !== undefined} options={optionsOf(modalityLabel)} value={form.modality}
          onChange={(value) => value && set({ modality: value as Modality, playersPerSide: defaultPlayers[value as Modality] })}
        />
        <NumberField label="Jogadores por time" min={2} max={22} value={form.playersPerSide} onChange={(value) => set({ playersPerSide: value ?? 2 })} />
        <Select label="Dia do jogo" options={optionsOf(dayLabel)} value={form.matchDay} onChange={(value) => value && set({ matchDay: value as DayOfWeek })} />
        <TextField label="Horário" type="time" value={form.startTime?.slice(0, 5) ?? ''} onChange={(value) => set({ startTime: value ? `${value}:00` : null })} />
        {onCreate && <PeriodFields value={dates} onChange={setDates} />}
      </Box>
      <TextField label="Local" value={form.location ?? ''} onChange={(value) => set({ location: value || null })} maxLength={200} />
      <Typography component="h3" fontWeight={700}>Pontos</Typography>
      <ScoringFields modality={form.modality} value={form.scoring} onChange={(scoring) => set({ scoring })} />
      <Typography component="h3" fontWeight={700}>Vagas dos suplentes</Typography>
      <Select label="Quem fica com a vaga" options={optionsOf(substituteOrderLabel)} value={form.substitutes.order} onChange={(value) => value && setSubstitutes({ order: value as SubstituteOrder })} />
      {form.substitutes.order === 'RecentAppearances' && (
        <NumberField label="Quantos jogos contar" min={1} max={100} value={form.substitutes.recentGames} onChange={(value) => setSubstitutes({ recentGames: value ?? 10 })} />
      )}
      <Switch label="Suplentes fixos antes dos esporádicos" checked={form.substitutes.fixedFirst} onChange={(fixedFirst) => setSubstitutes({ fixedFirst })} />
    </FormModal>
  )
}
