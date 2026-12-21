import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { NumberField, Select, ToggleGroup, Typography } from '@tessera-ts/assets'
import { IconActionButton } from '@tessera-ts/templates'
import type { Modality, RankingCriterion, RankingRule } from '../api/types'
import { rankingLabels, rankingPresets } from '../lib/ranking'
import { Row, Rows } from './Section'

interface Props {
  modality: Modality
  value: RankingRule
  onChange: (value: RankingRule) => void
  /** A temporada já começou: mostra a ordem sem deixar mudar. */
  locked?: boolean
}

/** Critérios da classificação em ordem: modelos prontos, subir, descer, tirar e colocar. */
export function RankingFields({ modality, value, onChange, locked = false }: Props) {
  const { criteria, minimumGames } = value
  const labels = rankingLabels(modality)
  const unused = (Object.keys(labels) as RankingCriterion[]).filter((criterion) => !criteria.includes(criterion))
  const setCriteria = (next: RankingCriterion[]) => onChange({ ...value, criteria: next })
  const preset = rankingPresets.find((p) => p.criteria.join() === criteria.join())?.value ?? null

  function move(index: number, step: 1 | -1) {
    const next = [...criteria]
    next.splice(index + step, 0, ...next.splice(index, 1))
    setCriteria(next)
  }

  return (
    <Box role="group" aria-label="Critérios da classificação" sx={{ display: 'grid', gap: 2, gridTemplateColumns: 'minmax(0, 1fr)' }}>
      <Box>
        <Typography component="h3" fontWeight={700}>Critérios da classificação</Typography>
        <Typography fontSize={14} textColor="text.secondary">
          {locked
            ? 'A temporada já começou, por isso os critérios não mudam mais.'
            : 'O primeiro decide; os outros desempatam, nesta ordem. Quem empata em tudo divide a posição. Depois que a temporada começa, não dá para mudar.'}
        </Typography>
      </Box>
      {!locked && (
        <ToggleGroup
          label="Modelos de critérios" size="small" value={preset} options={rankingPresets.map(({ value: id, label }) => ({ value: id, label }))}
          onChange={(id) => { const chosen = rankingPresets.find((p) => p.value === id); if (chosen) setCriteria(chosen.criteria) }}
        />
      )}
      <Rows label="Ordem dos critérios">
        {criteria.map((criterion, index) => (
          <Row key={criterion} end={!locked && (
            <Stack direction="row" spacing={0.5}>
              <IconActionButton action={{ icon: 'arrowUp', label: `Subir ${labels[criterion]}`, variant: 'plain', disabled: index === 0, onClick: () => move(index, -1) }} />
              <IconActionButton action={{ icon: 'arrowDown', label: `Descer ${labels[criterion]}`, variant: 'plain', disabled: index === criteria.length - 1, onClick: () => move(index, 1) }} />
              <IconActionButton action={{ icon: 'close', label: `Tirar ${labels[criterion]}`, variant: 'plain', disabled: criteria.length === 1, onClick: () => setCriteria(criteria.filter((c) => c !== criterion)) }} />
            </Stack>
          )}>
            <Typography textColor="text.secondary" width={28}>{index + 1}º</Typography>
            <Typography fontWeight={600}>{labels[criterion]}</Typography>
          </Row>
        ))}
      </Rows>
      {!locked && unused.length > 0 && (
        <Select label="Colocar critério" value={null} options={unused.map((criterion) => ({ value: criterion, label: labels[criterion] }))} onChange={(criterion) => criterion && setCriteria([...criteria, criterion as RankingCriterion])} />
      )}
      {criteria.includes('Performance') && (
        <NumberField
          label="Mínimo de jogos para o aproveitamento" min={1} max={100} disabled={locked} value={minimumGames} onChange={(games) => onChange({ ...value, minimumGames: games ?? 1 })}
          helperText="Quem jogou menos fica atrás, para um jogo só não valer 100%."
        />
      )}
    </Box>
  )
}
