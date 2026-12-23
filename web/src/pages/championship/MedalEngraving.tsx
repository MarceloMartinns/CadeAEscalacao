import Box from '@mui/material/Box'
import { useId } from 'react'
import { medalColors } from '../../theme/tessera'
import { medalNumerals } from './medalNumerals'

const STAR = 'M0-10 2.9-3.5 10-2.8 4.7 1.9 6.2 8.8 0 5.2-6.2 8.8-4.7 1.9-10-2.8-2.9-3.5Z'
/** Posição, tamanho e giro de cada estrela. */
const STARS = [[72, 24, .85, -12], [60, 80, .7, 10], [135, 76, .85, -8], [141, 17, .55, 14], [140, 46, .45, 0]]
/** Onde cada risco começa (embaixo) e termina (em cima), para as pontas não ficarem alinhadas. */
const LINES = [[14, 98, 34], [26, 106, 10], [42, 94, 22], [52, 106, -4], [68, 98, 8], [82, 106, -4], [98, 94, 4], [110, 106, 18], [126, 100, 10], [140, 106, 40]]
const SLOPE = 0.72

/** Gravação no metal do cartão: riscos na diagonal, estrelas discretas e a colocação entalhada, à direita. */
export function MedalEngraving({ place }: { place: number }) {
  const id = useId()
  const { border, text } = medalColors[place - 1]
  const numeral = medalNumerals[place - 1]
  // Luz embaixo e à direita do traço: é o que faz o corte parecer fundo.
  const carved = { filter: 'drop-shadow(.8px 1px 0 rgba(255, 255, 255, .6))' }
  return (
    <Box
      component="svg" viewBox="0 0 150 100" preserveAspectRatio="xMaxYMid slice" role="img" aria-label={`${place}º lugar`}
      sx={{ position: 'absolute', top: 0, right: 0, width: 150, height: '100%', pointerEvents: 'none' }}
    >
      <defs>
        <linearGradient id={`${id}-fade`}><stop offset="0" stopColor="#FFFFFF" stopOpacity="0" /><stop offset=".5" stopColor="#FFFFFF" /></linearGradient>
        <mask id={`${id}-mask`}><rect width="150" height="100" fill={`url(#${id}-fade)`} /></mask>
        {/* O filete é um vão: por ele aparece o metal do cartão. */}
        <mask id={`${id}-numeral`}>
          <rect x="-10" width="120" height="100" fill="#FFFFFF" />
          <path d={numeral.inline} fill="none" stroke="#000000" strokeWidth="1.8" strokeLinecap="round" />
        </mask>
      </defs>
      <g mask={`url(#${id}-mask)`}>
        <g style={carved} stroke={border} strokeWidth="2.6" strokeLinecap="round" opacity=".6">
          {LINES.map(([x, bottom, top]) => <path key={x} d={`M${x} ${bottom} ${x + (bottom - top) * SLOPE} ${top}`} />)}
        </g>
        <g style={carved} fill="none" stroke={text} strokeOpacity=".32" strokeWidth="1.2" strokeLinejoin="round">
          {STARS.map(([x, y, scale, turn]) => <path key={x} d={STAR} transform={`translate(${x} ${y}) rotate(${turn}) scale(${scale})`} />)}
        </g>
      </g>
      <g transform="translate(67 13) scale(.74)" style={{ filter: 'drop-shadow(1px 1.2px 0 rgba(255, 255, 255, .75)) drop-shadow(-.5px -.5px 0 rgba(0, 0, 0, .25))' }}>
        <path d={numeral.shape} fill={text} fillOpacity=".72" mask={`url(#${id}-numeral)`} />
      </g>
    </Box>
  )
}
