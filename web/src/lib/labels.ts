import type { SelectOption } from '@tessera-ts/assets'
import type {
  ClubRole, DayOfWeek, FriendlyStatus, GameDayStatus, Laterality, Modality, NotificationKind, PlayerKind, Position,
  SubstituteOrder, TournamentFormat, TournamentKind, TournamentRole, TournamentStatus,
} from '../api/types'

export const modalityLabel: Record<Modality, string> = {
  Football11: 'Futebol 11', Football7: 'Futebol 7', Futsal: 'Futsal', Volleyball: 'Vôlei', Basketball: 'Basquete',
}
export const modalityOptions = (modalities: Modality[]) => modalities.map((value) => ({ value, label: modalityLabel[value] }))
export const defaultPlayers: Record<Modality, number> = { Football11: 11, Football7: 7, Futsal: 5, Volleyball: 6, Basketball: 5 }
/** O que o placar conta em cada modalidade. */
export const scoreUnit: Record<Modality, string> = {
  Football11: 'gols', Football7: 'gols', Futsal: 'gols', Volleyball: 'sets', Basketball: 'pontos',
}
export const notificationLabel: Record<NotificationKind, { title: string; description: string }> = {
  GameListOpened: { title: 'Lista do jogo aberta', description: 'Quando a diretoria abre um jogo de um campeonato do seu clube.' },
  ClubMembership: { title: 'Convites de clube', description: 'Quando um clube convida você. Para a diretoria, também quando alguém pede para entrar.' },
  VotingOpened: { title: 'Votação aberta', description: 'Quando sai o placar de um jogo em que você jogou, para votar nos craques e perebas.' },
}
export const roleLabel: Record<ClubRole, string> = { President: 'Presidente', VicePresident: 'Vice-presidente', Member: 'Membro' }
export const kindLabel: Record<PlayerKind, string> = {
  Regular: 'Mensalista', FixedSubstitute: 'Suplente fixo', OccasionalSubstitute: 'Suplente esporádico',
}
export const substituteOrderLabel: Record<SubstituteOrder, string> = {
  SignUp: 'Quem colocou o nome primeiro', RecentAppearances: 'Quem mais jogou nos últimos jogos',
}
export const lateralityLabel: Record<Laterality, string> = { Right: 'Destro', Left: 'Canhoto', Both: 'Ambidestro' }
export const dayLabel: Record<DayOfWeek, string> = {
  Sunday: 'Domingo', Monday: 'Segunda-feira', Tuesday: 'Terça-feira', Wednesday: 'Quarta-feira', Thursday: 'Quinta-feira',
  Friday: 'Sexta-feira', Saturday: 'Sábado',
}
export const gameStatusLabel: Record<GameDayStatus, string> = {
  ListOpen: 'Lista aberta', Drafting: 'Montando os times', WaitingPartnerChoice: 'Dupla escolhendo o time',
  LineupReady: 'Escalação pronta', Finished: 'Encerrado', Cancelled: 'Cancelado',
}
export const formatLabel: Record<TournamentFormat, string> = {
  League: 'Pontos corridos', Knockout: 'Mata-mata', GroupsAndKnockout: 'Grupos e mata-mata',
}
export const tournamentStatusLabel: Record<TournamentStatus, string> = {
  Registration: 'Inscrições abertas', Rounds: 'Em andamento', Knockout: 'Mata-mata', Finished: 'Encerrado',
}
export const tournamentKindLabel: Record<TournamentKind, string> = { Teams: 'Por equipes', Individual: 'Individual', Clubs: 'Entre clubes' }
/** Quem disputa, no singular e no plural. */
export const competitorLabel: Record<TournamentKind, [string, string]> = {
  Teams: ['equipe', 'equipes'], Individual: ['competidor', 'competidores'], Clubs: ['clube', 'clubes'],
}
export const tournamentRoleLabel: Record<Exclude<TournamentRole, 'None'>, string> = {
  Organizer: 'Você organiza', Competitor: 'Você participa', Invited: 'Convite para responder', Requested: 'Pedido enviado',
}
/** Modalidade do sistema ou o esporte que a pessoa escreveu. */
export const sportName = ({ modality, sport }: { modality: Modality | null; sport: string | null }) => (modality ? modalityLabel[modality] : sport ?? '')
/** Vôlei e basquete sempre têm vencedor. */
export const hasDraws = (modality: Modality) => modality !== 'Volleyball' && modality !== 'Basketball'
export const friendlyStatusLabel: Record<FriendlyStatus, string> = {
  Proposed: 'Aguardando resposta', Scheduled: 'Marcado', Declined: 'Recusado', Finished: 'Encerrado', Cancelled: 'Cancelado',
}
/** Quantos vão: "8 de 14 vagas" ou, com a lista livre, "8 confirmados". */
export const spotsText = (going: number, max: number | null) =>
  max !== null ? `${going} de ${max} vagas` : going === 0 ? 'Ninguém na lista' : `${going} ${going === 1 ? 'confirmado' : 'confirmados'}`
export const positionLabel: Record<Position, string> = {
  Goalkeeper: 'Goleiro', CenterBack: 'Zagueiro', FullBack: 'Lateral', DefensiveMidfielder: 'Volante', Midfielder: 'Meia',
  Winger: 'Ponta', Forward: 'Atacante', Fixo: 'Fixo', Ala: 'Ala', Pivo: 'Pivô',
  Setter: 'Levantador', OutsideHitter: 'Ponteiro', Opposite: 'Oposto', MiddleBlocker: 'Central', Libero: 'Líbero',
  PointGuard: 'Armador', ShootingGuard: 'Ala-armador', SmallForward: 'Ala', PowerForward: 'Ala-pivô', Center: 'Pivô',
}

/** Opções de `Select` a partir de um mapa de rótulos. */
export const optionsOf = (labels: Record<string, string>): SelectOption[] =>
  Object.entries(labels).map(([value, label]) => ({ value, label }))
/** "Grupo A", "Grupo B"... a partir do número. */
export const groupName = (group: number) => `Grupo ${String.fromCharCode(64 + group)}`
/** "1 equipe", "3 equipes". */
export const countOf = (count: number, [one, many]: [string, string]) => `${count} ${count === 1 ? one : many}`
