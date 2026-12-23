import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { IconButton, Typography } from '@tessera-ts/assets'
import { TemplateIcon } from '@tessera-ts/templates'
import { addMonths, formatMonth } from '../lib/format'

interface MonthNavProps {
  /** Mês no formato "2026-12". */
  month: string
  onChange: (month: string) => void
}

/** Nome do mês entre as setas de anterior e próximo. */
export function MonthNav({ month, onChange }: MonthNavProps) {
  return (
    <Stack direction="row" sx={{ gap: 0.5, alignItems: 'center' }}>
      <Box sx={{ transform: 'scaleX(-1)' }}><IconButton icon={<TemplateIcon name="chevron" size="inherit" />} label="Mês anterior" onClick={() => onChange(addMonths(month, -1))} /></Box>
      <Box aria-live="polite" sx={{ minWidth: 160, textAlign: 'center' }}><Typography component="h3" fontSize={16} fontWeight={700}>{formatMonth(month)}</Typography></Box>
      <IconButton icon={<TemplateIcon name="chevron" size="inherit" />} label="Próximo mês" onClick={() => onChange(addMonths(month, 1))} />
    </Stack>
  )
}
