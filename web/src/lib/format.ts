/** A API manda datas sem hora como `aaaa-mm-dd`; `new Date` leria como UTC e voltaria um dia. */
export const parseDate = (iso: string) => new Date(`${iso}T00:00:00`)

export const toIsoDate = (date: Date) =>
  `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`

export const formatDate = (iso: string) => parseDate(iso).toLocaleDateString('pt-BR')

export function formatLongDate(iso: string) {
  const text = parseDate(iso).toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' })
  return text.charAt(0).toUpperCase() + text.slice(1)
}

export const formatDateTime = (iso: string) =>
  new Date(iso).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' })

export const formatPercent = (value: number) => `${value.toLocaleString('pt-BR', { minimumFractionDigits: 1 })}%`

export const formatSigned = (value: number) => (value > 0 ? `+${value}` : String(value).replace('-', '−'))

/** Placar do jogo; jogos antigos importados podem ter só o saldo, e aí aparece o nome de quem ganhou. */
export function formatResult(
  game: { scoreA: number | null; scoreB: number | null; difference: number | null }, teams: Record<'A' | 'B', { name: string }>,
) {
  if (game.scoreA !== null && game.scoreB !== null) return `${game.scoreA} x ${game.scoreB}`
  if (game.difference === null) return null
  if (game.difference === 0) return 'Empate'
  return `${teams[game.difference > 0 ? 'A' : 'B'].name} por ${Math.abs(game.difference)}`
}
