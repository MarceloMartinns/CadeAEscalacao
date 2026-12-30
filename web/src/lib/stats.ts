import type { Modality, PlayerStats } from '../api/types'
import { scoreUnit } from './labels'

export type StatKey = 'goals' | 'assists' | 'yellowCards' | 'redCards'
type Counts = Record<StatKey, number>
/** O que cada jogador fez, pelo id. Quem não está aqui não tem nada informado. */
export type Stats = Record<string, Partial<Counts>>

export interface ScoringTeam {
  name: string
  score: number | null
  players: { id: string; name: string }[]
}

interface StatInfo {
  key: StatKey
  /** Nome da aba e da coluna. */
  title: string
  /** "Gols de Bia". */
  many: string
  more: string
  less: string
  units: [string, string]
  /** Máximo por jogador num jogo. Sem ele, o limite é o placar. */
  max?: number
}

export const statInfo: StatInfo[] = [
  { key: 'goals', title: 'Gols', many: 'Gols', more: 'Mais um gol', less: 'Tirar gol', units: ['gol', 'gols'] },
  { key: 'assists', title: 'Assistências', many: 'Assistências', more: 'Mais uma assistência', less: 'Tirar assistência', units: ['assistência', 'assistências'] },
  { key: 'yellowCards', title: 'Amarelos', many: 'Cartões amarelos', more: 'Mais um cartão amarelo', less: 'Tirar cartão amarelo', units: ['amarelo', 'amarelos'], max: 2 },
  { key: 'redCards', title: 'Vermelhos', many: 'Cartões vermelhos', more: 'Mais um cartão vermelho', less: 'Tirar cartão vermelho', units: ['vermelho', 'vermelhos'], max: 1 },
]

const empty: Counts = { goals: 0, assists: 0, yellowCards: 0, redCards: 0 }

/** Só o futebol e o futsal registram gols, assistências e cartões. */
export const hasPlayerStats = (modality: Modality | null | undefined) => !!modality && scoreUnit[modality] === 'gols'

export const statOf = (stats: Stats, playerId: string, key: StatKey) => stats[playerId]?.[key] ?? 0

export const toStats = (list: PlayerStats[]): Stats => Object.fromEntries(
  list.map(({ playerId, goals, assists, yellowCards, redCards }) => [playerId, { goals, assists, yellowCards, redCards }]),
)

/** Como a API recebe: sem quem ficou com tudo em zero. */
export const fromStats = (stats: Stats): PlayerStats[] => Object.entries(stats)
  .map(([playerId, counts]) => ({ playerId, ...empty, ...counts }))
  .filter((line) => statInfo.some(({ key }) => line[key] > 0))

export const totalOf = (team: ScoringTeam, stats: Stats, key: StatKey) => team.players.reduce((total, p) => total + statOf(stats, p.id, key), 0)

/** O que não fecha com o placar e impede de salvar. As mesmas regras da API. */
export function statsProblems(teams: ScoringTeam[], stats: Stats): string[] {
  return teams.flatMap((team) => {
    const score = team.score ?? 0
    const [goals, assists] = [totalOf(team, stats, 'goals'), totalOf(team, stats, 'assists')]
    return [
      goals > score && `${team.name}: os gols passam do placar (${goals} de ${score}).`,
      assists > score && `${team.name}: as assistências passam do placar (${assists} de ${score}).`,
      ...(goals > score || assists > score ? [] : team.players
        .filter((p) => statOf(stats, p.id, 'goals') + statOf(stats, p.id, 'assists') > score)
        .map((p) => `${p.name}: ninguém dá assistência para o próprio gol. Tire um gol ou uma assistência.`)),
    ].filter((text) => text !== false)
  })
}

/** "Zeca (3), Bia", de quem fez mais para quem fez menos. */
export const statText = (players: ScoringTeam['players'], stats: Stats, key: StatKey) => players
  .map((p) => ({ name: p.name, count: statOf(stats, p.id, key) }))
  .filter((p) => p.count > 0)
  .sort((a, b) => b.count - a.count || a.name.localeCompare(b.name))
  .map((p) => (p.count > 1 ? `${p.name} (${p.count})` : p.name)).join(', ')

/** Soma o que cada jogador fez em vários jogos. */
export function sumStats(lines: PlayerStats[]): Map<string, Counts> {
  const totals = new Map<string, Counts>()
  for (const line of lines) {
    const total = totals.get(line.playerId) ?? { ...empty }
    for (const { key } of statInfo) total[key] += line[key]
    totals.set(line.playerId, total)
  }
  return totals
}
