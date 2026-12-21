import Box from '@mui/material/Box'
import { NumberField } from '@tessera-ts/assets'
import type { Modality, Scoring } from '../api/types'

export function ScoringFields({ modality, value, onChange }: { modality: Modality; value: Scoring; onChange: (value: Scoring) => void }) {
  const field = (key: keyof Scoring, label: string) => (
    <NumberField key={key} label={label} min={0} max={100} value={value[key]} onChange={(points) => onChange({ ...value, [key]: points ?? 0 })} />
  )
  const allowsDraw = modality !== 'Volleyball' && modality !== 'Basketball'
  return (
    <Box role="group" aria-label="Pontos por resultado" sx={{ display: 'grid', gap: 2, gridTemplateColumns: 'repeat(auto-fit, minmax(130px, 1fr))' }}>
      {field('win', 'Vitória')}
      {allowsDraw && field('draw', 'Empate')}
      {field('loss', 'Derrota')}
      {value.tieBreakWin !== null && field('tieBreakWin', 'Vitória no último set')}
      {value.tieBreakLoss !== null && field('tieBreakLoss', 'Derrota no último set')}
    </Box>
  )
}
