/** Espelho dos contratos (DTOs) da API em C#. */

export type Modality = 'Football11' | 'Football7' | 'Futsal' | 'Volleyball' | 'Basketball'
export type Laterality = 'Right' | 'Left' | 'Both'
export type ClubRole = 'Member' | 'VicePresident' | 'President'
export type PlayerKind = 'Regular' | 'FixedSubstitute' | 'OccasionalSubstitute'
export type SubstituteOrder = 'SignUp' | 'RecentAppearances'
export type Side = 'A' | 'B'
export type GameDayStatus = 'ListOpen' | 'Drafting' | 'WaitingPartnerChoice' | 'LineupReady' | 'Finished' | 'Cancelled'
export type TournamentFormat = 'League' | 'Knockout' | 'GroupsAndKnockout'
export type TournamentStatus = 'Registration' | 'Rounds' | 'Knockout' | 'Finished'
export type InvitationStatus = 'Pending' | 'Accepted' | 'Declined'
export type FriendlyStatus = 'Proposed' | 'Scheduled' | 'Declined' | 'Finished' | 'Cancelled'
export type DayOfWeek = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday'
export type Position =
  | 'Goalkeeper' | 'CenterBack' | 'FullBack' | 'DefensiveMidfielder' | 'Midfielder' | 'Winger' | 'Forward'
  | 'Fixo' | 'Ala' | 'Pivo'
  | 'Setter' | 'OutsideHitter' | 'Opposite' | 'MiddleBlocker' | 'Libero'
  | 'PointGuard' | 'ShootingGuard' | 'SmallForward' | 'PowerForward' | 'Center'

export interface CreatedId { id: string }
/** `name` é o apelido ou, sem ele, o nome completo. */
export interface Person { id: string; name: string; fullName: string | null; photoUrl: string | null; hasAccount: boolean }

export interface Profile {
  firstName: string
  lastName: string
  nickname: string | null
  weightKg: number
  heightCm: number
  birthDate: string
  preferredFoot: Laterality
  preferredHand: Laterality
  modalities: Modality[]
}
export interface Me { email: string; personId: string | null; photoUrl: string | null; profile: Profile | null }

export interface HomeGame {
  id: string
  championshipId: string
  championshipName: string
  clubName: string
  date: string
  status: GameDayStatus
  isOnTheList: boolean
  action: 'None' | 'AssignSides' | 'ChooseSide'
}
export interface HomeChampionship {
  id: string
  name: string
  clubName: string
  place: number | null
  points: number
  games: number
  performance: number
  seasonName: string | null
}
export interface HomeFriendly {
  id: string
  clubId: string
  clubName: string
  opponentName: string
  modality: Modality
  playsAt: string
  location: string | null
  status: FriendlyStatus
  isGoing: boolean | null
  isWaiting: boolean
  goingCount: number
  maxPlayers: number | null
}
export interface HomeAlert { kind: 'JoinRequest' | 'Invitation' | 'FriendlyInvitation' | 'ClubInvitation'; clubId: string; clubName: string; tournamentId: string | null; text: string }
export interface Home { games: HomeGame[]; friendlies: HomeFriendly[]; championships: HomeChampionship[]; alerts: HomeAlert[] }

export interface ClubProfile {
  name: string
  nickname: string
  /** De uma a três, em #RRGGBB. A primeira pinta as telas do clube. */
  colors: string[]
  /** Código ISO de duas letras. */
  country: string
  region: string | null
  modalities: Modality[]
  /** O clube privado só aparece na busca para os membros dele. */
  isPublic: boolean
}
export interface ClubSummary { id: string; profile: ClubProfile; crestUrl: string | null; memberCount: number; myRole: ClubRole | null; hasPendingRequest: boolean }
export interface Skill { id: string; name: string }
export interface ClubDetails {
  id: string
  profile: ClubProfile
  crestUrl: string | null
  myId: string
  myRole: ClubRole
  members: { person: Person; role: ClubRole }[]
  skills: Skill[]
  joinRequests: { id: string; person: Person }[]
  /** Convites esperando resposta; só a diretoria recebe. */
  invitations: { id: string; person: Person }[]
}
export interface PersonSkills {
  person: Person
  skills: { skillId: string; average: number | null; votes: number; myScore: number | null }[]
}

/** O que os companheiros veem de um jogador no campeonato. Sem cadastro, os dados pessoais são nulos. */
export interface PlayerProfile {
  person: Person
  kind: PlayerKind | null
  positions: Position[]
  age: number | null
  weightKg: number | null
  heightCm: number | null
  preferredFoot: Laterality | null
  preferredHand: Laterality | null
  seasonAverage: number | null
  ratedGames: number
}
export interface SeasonProfiles { seasonName: string | null; usesFeet: boolean; hiddenGames: number; players: PlayerProfile[] }

export interface Team { id: string; clubId: string; clubName: string; name: string; modality: Modality; color: string; playerIds: string[] }
/** O amistoso visto pelo clube aberto: `score` e as listas são dele. */
export interface Friendly {
  id: string
  opponentClubId: string | null
  opponentName: string
  opponentCrestUrl: string | null
  modality: Modality
  playsAt: string
  location: string | null
  /** Vagas de cada clube; nulo é livre. */
  maxPlayers: number | null
  status: FriendlyStatus
  score: number | null
  opponentScore: number | null
  isHost: boolean
  canManage: boolean
  canAnswer: boolean
  canAttend: boolean
  canManageList: boolean
  /** Minha resposta; nula enquanto não respondi. */
  isGoing: boolean | null
  going: Person[]
  waiting: Person[]
  notGoing: Person[]
}

export interface Scoring { win: number; draw: number; loss: number; tieBreakWin: number | null; tieBreakLoss: number | null }
export interface SubstitutePolicy { order: SubstituteOrder; fixedFirst: boolean; recentGames: number }
/** Nome e cor (#RRGGBB) de um dos times. O que ficar nulo usa o padrão. */
export interface TeamLook { name: string | null; color: string | null }
export interface ChampionshipSettings {
  name: string
  modality: Modality
  playersPerSide: number
  matchDay: DayOfWeek
  startTime: string | null
  location: string | null
  scoring: Scoring
  substitutes: SubstitutePolicy
  teamA: TeamLook
  teamB: TeamLook
}
export interface NewChampionship { settings: ChampionshipSettings; season: Omit<Season, 'id' | 'hasStarted'> }
export interface ChampionshipSummary { id: string; clubId: string; name: string; modality: Modality; rosterCount: number }
export interface RosterPlayer {
  person: Person
  kind: PlayerKind
  positions: Position[]
  rating: number | null
  partnerId: string | null
  rotationOrder: number | null
}
export type RankingCriterion = 'Points' | 'Games' | 'Difference' | 'Wins' | 'Losses' | 'Performance' | 'LastWin'
/** Critérios na ordem em que valem. O mínimo de jogos só conta com o aproveitamento na lista. */
export interface RankingRule { criteria: RankingCriterion[]; minimumGames: number }
/** Os critérios só mudam enquanto a temporada não começou. */
export interface Season { id: string; name: string; startsOn: string; endsOn: string; ranking: RankingRule; hasStarted: boolean }
export interface ChampionshipDetails {
  id: string
  clubId: string
  clubName: string
  isBoard: boolean
  isPresident: boolean
  myId: string
  settings: ChampionshipSettings
  allowsDraw: boolean
  availablePositions: Position[]
  roster: RosterPlayer[]
  pairs: { id: string; firstId: string; secondId: string }[]
  rotation: string[]
  seasons: Season[]
}
export type GameOutcome = 'Win' | 'Draw' | 'Loss'
export interface RecentResult {
  date: string
  /** `null` quando a pessoa não jogou. */
  outcome: GameOutcome | null
}
export interface RankingRow {
  place: number
  person: Person
  isSubstitute: boolean
  points: number
  games: number
  wins: number
  draws: number
  losses: number
  difference: number
  performance: number
  lastWin: string | null
  /** Últimos 5 jogos, do mais antigo ao mais recente. */
  recentResults: RecentResult[]
}

/** Pontos por jogo. `results` usa o id do jogo; quem não jogou fica de fora. */
export interface ChampionshipHistory {
  games: { id: string; date: string }[]
  rows: { person: Person; points: number; results: Record<string, number> }[]
}

export interface GameDaySummary {
  id: string
  date: string
  status: GameDayStatus
  scoreA: number | null
  scoreB: number | null
  difference: number | null
  coachName: string | null
}
/** Totais da votação. Empate no topo dá mais de um craque ou pereba. */
export interface VotingResult {
  average: number | null
  scores: number
  bestVotes: number
  worstVotes: number
  isBest: boolean
  isWorst: boolean
}
export interface VotingEntry {
  id: string
  person: Person | null
  side: Side | null
  myScore: number | null
  /** Nulo enquanto eu ainda posso votar e não votei. */
  result: VotingResult | null
}
export interface GameVoting {
  isOpen: boolean
  closesOn: string | null
  canVote: boolean
  hasVoted: boolean
  ballots: number
  myEntryId: string | null
  myBestEntryId: string | null
  myWorstEntryId: string | null
  entries: VotingEntry[]
}
/** Os mais votados de um jogo. Pessoa nula é goleiro de aluguel ou nome não identificado. */
export interface Award {
  people: (Person | null)[]
  votes: number
}
export interface GameAwards {
  gameDayId: string
  date: string
  /** A votação ainda não fechou. */
  isOpen: boolean
  best: Award
  worst: Award
}
export interface ChampionshipAwards {
  year: number
  years: number[]
  games: GameAwards[]
  /** Jogos em que eu ainda posso votar: o resultado só aparece depois. */
  hiddenGames: number
}
export interface GameEntry {
  id: string
  person: Person | null
  kind: PlayerKind | null
  side: Side | null
  recentGames: number
  positions: Position[]
  rating: number | null
}
export interface GameDayDetails {
  id: string
  championshipId: string
  championshipName: string
  clubId: string
  date: string
  status: GameDayStatus
  capacity: number
  allowsDraw: boolean
  teamA: TeamLook
  teamB: TeamLook
  playing: GameEntry[]
  waiting: GameEntry[]
  out: GameEntry[]
  coachEntryId: string | null
  partnerEntryId: string | null
  scoreA: number | null
  scoreB: number | null
  difference: number | null
  permissions: { isBoard: boolean; canManageList: boolean; canSetPartner: boolean; canAssignSides: boolean; canChooseSide: boolean; canSignUp: boolean; myEntryId: string | null }
}

export interface TournamentSettings {
  name: string
  modality: Modality
  format: TournamentFormat
  scoring: Scoring | null
  startsOn: string
  endsOn: string
  doubleRound: boolean
  groupCount: number
  qualifiersPerGroup: number
}
export interface TournamentSummary {
  id: string
  name: string
  modality: Modality
  format: TournamentFormat
  status: TournamentStatus
  organizerName: string
  myClubStatus: InvitationStatus
}
export interface StandingLine {
  place: number
  teamId: string
  points: number
  games: number
  wins: number
  draws: number
  losses: number
  scoreFor: number
  scoreAgainst: number
  difference: number
}
export interface Fixture {
  id: string
  isKnockout: boolean
  round: number
  slot: number
  group: number | null
  homeTeamId: string | null
  awayTeamId: string | null
  playsAt: string | null
  homeScore: number | null
  awayScore: number | null
  homePenalties: number | null
  awayPenalties: number | null
  winnerId: string | null
}
export interface TournamentDetails {
  id: string
  settings: TournamentSettings
  status: TournamentStatus
  allowsDraw: boolean
  isOrganizer: boolean
  organizerClubId: string
  championTeamId: string | null
  clubs: { clubId: string; name: string; status: InvitationStatus; isMyBoard: boolean }[]
  teams: Team[]
  standings: { group: number | null; lines: StandingLine[] }[]
  fixtures: Fixture[]
}
