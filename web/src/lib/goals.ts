import type { Modality, PlayerGoals } from '../api/types'
import { scoreUnit } from './labels'

/** Gols por jogador, pelo id. Quem não está aqui não tem gols informados. */
export type Goals = Record<string, number>

export interface ScoringTeam {
  name: string
  score: number | null
  players: { id: string; name: string }[]
}

/** Só o placar em gols tem autor. */
export const hasScorers = (modality: Modality | null | undefined) => !!modality && scoreUnit[modality] === 'gols'

export const toGoals = (list: PlayerGoals[]): Goals => Object.fromEntries(list.map((g) => [g.playerId, g.goals]))

/** Como a API recebe: sem quem ficou em zero. */
export const fromGoals = (goals: Goals): PlayerGoals[] => Object.entries(goals).filter(([, count]) => count > 0).map(([playerId, count]) => ({ playerId, goals: count }))

export const goalsOf = (team: ScoringTeam, goals: Goals) => team.players.reduce((total, p) => total + (goals[p.id] ?? 0), 0)

/** Os jogadores somam mais gols do que o placar do time. */
export const exceedsScore = (team: ScoringTeam, goals: Goals) => goalsOf(team, goals) > (team.score ?? 0)

/** "Zeca (3), Bia", de quem fez mais para quem fez menos. */
export const scorersText = (players: ScoringTeam['players'], goals: Goals) => players
  .filter((p) => goals[p.id])
  .sort((a, b) => goals[b.id] - goals[a.id] || a.name.localeCompare(b.name))
  .map((p) => (goals[p.id] > 1 ? `${p.name} (${goals[p.id]})` : p.name)).join(', ')
