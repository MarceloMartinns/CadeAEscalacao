import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Checkbox, Chip, Tabs, Typography } from '@tessera-ts/assets'
import { useId, useState } from 'react'
import type { Modality, SportPosition } from '../api/types'
import { modalityLabel } from '../lib/labels'
import { chosenOf, lineLabel, modalityOrder, positionsOf, type Line } from '../lib/positions'
import { lineColor } from '../theme/tessera'

const LINES: Line[] = ['defense', 'midfield', 'attack']

function PositionPill({ code, name, line }: { code: string; name?: string; line: Line }) {
  return <Chip label={code} size="medium" fontWeight={700} aria-label={name} {...lineColor[line]} />
}

interface PickerProps {
  /** Esportes que viram abas. */
  modalities: Modality[]
  value: SportPosition[]
  onChange: (positions: SportPosition[]) => void
}

/** Escolha das posições, com uma aba por esporte e a sigla de cada uma na cor do setor. */
export function PositionPicker({ modalities, value, onChange }: PickerProps) {
  const [open, setOpen] = useState<string>()
  const panelId = useId()
  const sports = modalityOrder.filter((modality) => modalities.includes(modality))
  const current = sports.find((modality) => modality === open) ?? sports[0]
  if (!current) return null

  return (
    <div>
      <Tabs
        aria-label="Posições por esporte" value={current} onChange={setOpen}
        items={sports.map((modality) => ({ value: modality, label: modalityLabel[modality], panelId }))}
      />
      <Box
        id={panelId} role="tabpanel" aria-label={modalityLabel[current]}
        sx={{ pt: 2, display: 'grid', gap: 2, alignItems: 'start', gridTemplateColumns: 'repeat(auto-fit, minmax(min(220px, 100%), 1fr))' }}
      >
        {LINES.map((line) => (
          <Box key={line} role="group" aria-label={lineLabel[line]}>
            <Typography component="h4" fontSize={14} fontWeight={700}>{lineLabel[line]}</Typography>
            <Stack sx={{ mt: 0.5 }}>
              {positionsOf[current].filter((p) => p.line === line).map(({ position, code, name }) => {
                const isChosen = value.some((p) => p.modality === current && p.position === position)
                return (
                  // O rótulo cobre a linha inteira: clicar na sigla ou no nome também marca.
                  <Box key={position} component="label" sx={{ display: 'flex', alignItems: 'center', gap: 1, minHeight: 40, cursor: 'pointer' }}>
                    <Checkbox
                      hideLabel label={`${code}, ${name}`} checked={isChosen}
                      onChange={(checked) => onChange(checked
                        ? [...value, { modality: current, position }]
                        : value.filter((p) => p.modality !== current || p.position !== position))}
                    />
                    <Box sx={{ minWidth: 64 }}><PositionPill code={code} line={line} /></Box>
                    <Typography component="span" fontSize={14}>{name}</Typography>
                  </Box>
                )
              })}
            </Stack>
          </Box>
        ))}
      </Box>
    </div>
  )
}

/** Siglas das posições de alguém. Com mais de um esporte, cada um fica numa linha com o nome dele. */
export function PositionPills({ positions }: { positions: SportPosition[] }) {
  const sports = modalityOrder.filter((modality) => positions.some((p) => p.modality === modality))
  return (
    <Stack sx={{ gap: 0.75 }}>
      {sports.map((modality) => (
        <Stack key={modality} direction="row" sx={{ gap: 0.5, flexWrap: 'wrap', alignItems: 'center' }}>
          {sports.length > 1 && <Typography component="span" fontSize={14} textColor="text.secondary">{modalityLabel[modality]}:</Typography>}
          {chosenOf(positions, modality).map(({ position, ...pill }) => <PositionPill key={position} {...pill} />)}
        </Stack>
      ))}
    </Stack>
  )
}
