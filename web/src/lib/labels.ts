import type { SelectOption } from '@tessera-ts/assets'
import type {
  ClubRole, DayOfWeek, FriendlyStatus, GameDayStatus, InvitationStatus, Laterality, Modality, PlayerKind, Position,
  SubstituteOrder, TournamentFormat, TournamentStatus,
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
export const invitationLabel: Record<InvitationStatus, string> = { Pending: 'Convidado', Accepted: 'Participa', Declined: 'Recusou' }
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
