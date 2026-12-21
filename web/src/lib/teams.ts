import { getContrastRatio } from '@mui/material/styles'
import type { Side, TeamLook } from '../api/types'
import { inkOf, readableOn } from '../theme/brand'

export const SIDES = ['A', 'B'] as const

/** Usados quando o campeonato não define nome ou cor. */
const defaults = { A: { name: 'Time A', color: '#166534' }, B: { name: 'Time B', color: '#9A3412' } }

interface Looks { teamA: TeamLook; teamB: TeamLook }

export interface Team {
  name: string
  /** Letra para os botões pequenos. */
  short: string
  color: string
  /** Texto sobre `color`. */
  text: string
  /** A cor como texto sobre o branco. */
  ink: string
  /** Botão com a cor do time. As quase brancas escurecem, para não sumir no fundo. */
  button: { color: string; text: string }
}

const nameOr = (look: TeamLook, side: Side) => look.name?.trim() || defaults[side].name
const colorOr = (look: TeamLook, side: Side) => look.color ?? defaults[side].color

/** Nome e cores dos dois times, com o padrão no que o campeonato não definiu. */
export function teamsOf({ teamA, teamB }: Looks): Record<Side, Team> {
  const looks = { A: teamA, B: teamB }
  // Time sem nome próprio usa A ou B. Se as iniciais empatam, os dois voltam a ser A e B.
  const initial = (side: Side) => looks[side].name?.trim().charAt(0).toUpperCase() || side
  const isTied = initial('A') === initial('B')
  const team = (side: Side): Team => {
    const color = colorOr(looks[side], side)
    const ink = inkOf(color)
    const fill = getContrastRatio(color, '#FFFFFF') >= 1.4 ? color : ink
    return {
      name: nameOr(looks[side], side), short: isTied ? side : initial(side), color, text: readableOn(color), ink,
      button: { color: fill, text: readableOn(fill) },
    }
  }
  return { A: team('A'), B: team('B') }
}

/** O que impede distinguir os dois times na tela, contando os padrões. */
export const teamConflicts = ({ teamA, teamB }: Looks) => ({
  name: nameOr(teamA, 'A').toLowerCase() === nameOr(teamB, 'B').toLowerCase(),
  color: colorOr(teamA, 'A') === colorOr(teamB, 'B'),
})
