import type { Modality, RankingCriterion, RankingRule, Season } from '../api/types'
import { scoreUnit } from './labels'

/** Modelos prontos; o primeiro é o padrão. */
export const rankingPresets: { value: string; label: string; criteria: RankingCriterion[] }[] = [
  { value: 'frequency', label: 'Frequência', criteria: ['Points', 'Games', 'Difference'] },
  { value: 'results', label: 'Resultado', criteria: ['Points', 'Wins', 'Difference'] },
  { value: 'performance', label: 'Rendimento', criteria: ['Performance', 'Points', 'Difference'] },
]

export const defaultRanking: RankingRule = { criteria: rankingPresets[0].criteria, minimumGames: 5 }

export const rankingLabels = (modality: Modality): Record<RankingCriterion, string> => ({
  Points: 'Pontos',
  Games: 'Mais jogos',
  Difference: `Saldo de ${scoreUnit[modality]}`,
  Wins: 'Mais vitórias',
  Losses: 'Menos derrotas',
  Performance: 'Aproveitamento',
  LastWin: 'Vitória mais recente',
})

/** Os critérios em texto: "pontos, mais jogos e saldo de gols". */
export function describeRanking({ criteria, minimumGames }: RankingRule, modality: Modality) {
  const labels = rankingLabels(modality)
  return new Intl.ListFormat('pt-BR').format(criteria.map((criterion) => {
    const text = labels[criterion].toLowerCase()
    return criterion === 'Performance' ? `${text} (mínimo de ${minimumGames} ${minimumGames === 1 ? 'jogo' : 'jogos'})` : text
  }))
}

/** Critérios da temporada mostrada. Somando todos os jogos, valem os da última que começou, como na API. */
export const rankingOf = (seasons: Season[], seasonId?: string) =>
  (seasonId ? seasons.find((s) => s.id === seasonId) : seasons.find((s) => s.hasStarted))?.ranking ?? defaultRanking
