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

/** Valor em reais; negativo é dívida. */
export const formatMoney = (value: number) => value.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' })

/** Dia e mês, para listas de jogos do mesmo ano. */
export const formatDay = (iso: string) => iso.slice(5).split('-').reverse().join('/')

/** Dia e dia da semana curtos, para a caixinha de data: "13/12" e "Dom". */
export function shortDate(iso: string) {
  const weekday = parseDate(iso).toLocaleDateString('pt-BR', { weekday: 'short' }).replace('.', '')
  return { weekday: weekday.charAt(0).toUpperCase() + weekday.slice(1), day: formatDay(iso) }
}

/** "2026-12" vira "dezembro de 2026". */
export const formatMonth = (month: string) => parseDate(`${month}-01`).toLocaleDateString('pt-BR', { month: 'long', year: 'numeric' })

/** Anda pelos meses: "2026-12" mais 1 é "2027-01". */
export function addMonths(month: string, count: number) {
  const [year, number] = month.split('-').map(Number)
  return toIsoDate(new Date(year, number - 1 + count, 1)).slice(0, 7)
}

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
