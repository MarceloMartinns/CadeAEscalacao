import type { ChampionshipSettings, GameDayDetails, GameEntry } from '../api/types'
import { formatLongDate, formatResult } from './format'
import { SIDES, teamsOf } from './teams'

const nameOf = (entry?: GameEntry) => entry?.person?.name ?? 'Goleiro de aluguel'
const numbered = (entries: GameEntry[]) => entries.map((entry, index) => `${index + 1}. ${nameOf(entry)}`).join('\n')

interface MessageOptions {
  day: GameDayDetails
  settings: Pick<ChampionshipSettings, 'startTime' | 'location'>
  /** Endereço do jogo no site. Sem ele, a mensagem vai sem link. */
  link?: string | null
}

/** Texto do jogo para o WhatsApp, conforme a fase: a lista, os times ou o placar. Entre `*` fica em negrito lá. */
export function gameMessage({ day, settings, link }: MessageOptions) {
  const time = settings.startTime ? `, às ${settings.startTime.slice(0, 5)}` : ''
  const isOver = day.status === 'Finished' || day.status === 'Cancelled'
  const blocks = [
    [
      `*${day.championshipName}*`,
      `📅 ${formatLongDate(day.date)}${isOver ? '' : time}`,
      !isOver && settings.location && `📍 ${settings.location}`,
    ].filter(Boolean).join('\n'),
    ...phaseBlocks(day),
    link && `${day.status === 'ListOpen' ? 'Coloque ou tire seu nome' : 'Veja o jogo'}: ${link}`,
  ]
  return blocks.filter(Boolean).join('\n\n')
}

function phaseBlocks(day: GameDayDetails) {
  const coach = day.playing.find((entry) => entry.id === day.coachEntryId)
  const partner = day.playing.find((entry) => entry.id === day.partnerEntryId)
  switch (day.status) {
    case 'Cancelled':
      return ['❌ *Jogo cancelado.*']
    case 'ListOpen':
    case 'Drafting': {
      const openSpots = day.capacity - day.playing.length
      const isOpen = day.status === 'ListOpen'
      return [
        !isOpen && `Lista fechada.${coach && partner ? ` ${nameOf(coach)} está montando os times.` : ''}`,
        [`*Vão jogar (${day.playing.length} de ${day.capacity})*`, numbered(day.playing) || 'Ninguém na lista.'].join('\n'),
        isOpen && openSpots > 0 && `⚠️ ${openSpots === 1 ? 'Falta 1 jogador.' : `Faltam ${openSpots} jogadores.`}`,
        day.waiting.length > 0 && `*Suplência*\n${numbered(day.waiting)}`,
        isOpen && day.out.length > 0 && `*Não vão:* ${day.out.map(nameOf).join(', ')}`,
      ]
    }
    case 'WaitingPartnerChoice':
      return [`${nameOf(partner)} escolhe um time, e ${nameOf(coach)} vai para o outro.`, ...teamBlocks(day)]
    default:
      return [result(day), ...teamBlocks(day)]
  }
}

function teamBlocks(day: GameDayDetails) {
  const teams = teamsOf(day)
  return SIDES.map((side) => {
    const names = day.playing.filter((entry) => entry.side === side)
    return names.length > 0 && `*${teams[side].name}*\n${numbered(names)}`
  })
}

/** Placar com os nomes dos times; jogo antigo pode ter só o saldo. */
function result(day: GameDayDetails) {
  if (day.status !== 'Finished') return null
  const teams = teamsOf(day)
  const text = formatResult(day, teams)
  const hasScore = day.scoreA !== null && day.scoreB !== null
  return text && `🏁 *${hasScore ? `${teams.A.name} ${text} ${teams.B.name}` : text}*`
}
