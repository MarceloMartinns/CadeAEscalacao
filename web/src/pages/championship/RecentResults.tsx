import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Rating, Tooltip, Typography } from '@tessera-ts/assets'
import type { GameOutcome, RecentResult } from '../../api/types'
import { formatDate } from '../../lib/format'

/** Contraste de pelo menos 3:1 no branco e na linha destacada da tabela. O amarelo consegue isso pelo contorno. */
const outcomes: Record<GameOutcome, { label: string; color: string; outline?: string }> = {
  Win: { label: 'Vitória', color: '#15803D' },
  Draw: { label: 'Empate', color: '#FACC15', outline: '#A16207' },
  Loss: { label: 'Derrota', color: '#DC2626' },
}

/** Só o contorno: a pessoa não jogou. */
const missed = { label: 'Não jogou', color: 'none', outline: '#6B7280' }

const styleOf = (outcome: GameOutcome | null) => (outcome ? outcomes[outcome] : missed)

function OutcomeStar({ outcome, label }: { outcome: GameOutcome | null; label: string }) {
  const { label: text, color, outline } = styleOf(outcome)
  return (
    <Box component="span" sx={{ display: 'inline-flex', '& path': { fill: color, stroke: outline ?? color, strokeWidth: 1.25 } }}>
      <Rating label={label} hideLabel value={1} max={1} readOnly size={20} valueText={() => text} />
    </Box>
  )
}

/** Uma estrela por jogo do campeonato, os mesmos para todos, do mais antigo ao mais recente. */
export function RecentResults({ results }: { results: RecentResult[] }) {
  return (
    <Stack direction="row" sx={{ gap: 0.25, justifyContent: 'flex-end' }}>
      {results.map(({ date, outcome }) => (
        <Tooltip key={date} title={`${styleOf(outcome).label} em ${formatDate(date)}`}>
          <Box component="span" sx={{ display: 'inline-flex' }}><OutcomeStar outcome={outcome} label={formatDate(date)} /></Box>
        </Tooltip>
      ))}
    </Stack>
  )
}

/** O que cada cor quer dizer. À direita na tela larga, embaixo das estrelas; à esquerda, em duas colunas, no celular. */
export function RecentResultsLegend({ allowsDraw }: { allowsDraw: boolean }) {
  const shown: (GameOutcome | null)[] = allowsDraw ? ['Win', 'Draw', 'Loss', null] : ['Win', 'Loss', null]
  return (
    <Stack sx={{ mt: 1.5, columnGap: 2, rowGap: 0.75, flexDirection: { xs: 'column', md: 'row' }, alignItems: { xs: 'flex-start', md: 'center' }, justifyContent: 'flex-end' }}>
      <Box sx={{ display: { xs: 'grid', sm: 'flex' }, gridTemplateColumns: 'repeat(2, auto)', columnGap: { xs: 3, sm: 2 }, rowGap: 0.5 }}>
        {shown.map((outcome) => (
          <Stack key={styleOf(outcome).label} direction="row" sx={{ gap: 0.5, alignItems: 'center' }}>
            <Box component="span" aria-hidden sx={{ display: 'inline-flex' }}><OutcomeStar outcome={outcome} label="Legenda" /></Box>
            <Typography component="span" fontSize={13} textColor="text.secondary">{styleOf(outcome).label}</Typography>
          </Stack>
        ))}
      </Box>
      <Typography component="span" fontSize={13} textColor="text.secondary">Últimos 5 jogos do campeonato; o mais recente fica à direita.</Typography>
    </Stack>
  )
}
