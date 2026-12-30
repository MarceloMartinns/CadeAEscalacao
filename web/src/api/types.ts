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
/** Equipes com jogadores, um contra um ou clubes inteiros. */
export type TournamentKind = 'Teams' | 'Individual' | 'Clubs'
export type TournamentRole = 'None' | 'Requested' | 'Invited' | 'Competitor' | 'Organizer'
export type EntrantStatus = 'Requested' | 'Invited' | 'Accepted'
export type FriendlyStatus = 'Proposed' | 'Scheduled' | 'Declined' | 'Finished' | 'Cancelled'
export type DayOfWeek = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday'
export type Position =
  | 'Goalkeeper' | 'Fixo' | 'RightAla' | 'LeftAla' | 'Pivo'
  | 'CenterBack' | 'RightBack' | 'LeftBack' | 'DefensiveMidfielder' | 'Midfielder' | 'AttackingMidfielder' | 'RightMidfielder' | 'LeftMidfielder'
  | 'RightWinger' | 'LeftWinger' | 'SecondStriker' | 'Forward' | 'CenterForward'
  | 'Setter' | 'OutsideHitter' | 'Opposite' | 'MiddleBlocker' | 'Libero'
  | 'PointGuard' | 'ShootingGuard' | 'SmallForward' | 'PowerForward' | 'Center'
/** Posição numa modalidade: a pessoa pode ser goleiro num esporte e zagueiro em outro. */
export interface SportPosition { modality: Modality; position: Position }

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
  positions: SportPosition[]
}
export interface Me { email: string; personId: string | null; photoUrl: string | null; profile: Profile | null }

/** `controller` é quem responde pelo sistema. Nulo: ainda não configurado. */
export interface PrivacyInfo { version: string; controller: string | null; contact: string | null }
/** O que muda se a pessoa excluir a conta. Com clubes em `clubsToHandOver`, ela ainda não pode. */
export interface AccountDeletion { hasPassword: boolean; clubsToHandOver: string[]; clubsLeftAlone: string[]; tournamentsLeftAlone: string[] }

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
/** `title` é o nome do clube ou do campeonato; o aviso de campeonato e o de fotos denunciadas não têm clube. */
export interface HomeAlert { kind: 'ImageReport' | 'JoinRequest' | 'Tournament' | 'FriendlyInvitation' | 'ClubInvitation'; clubId: string | null; title: string; tournamentId: string | null; text: string }
export type ImageReportReason = 'Nudity' | 'Violence' | 'Offensive' | 'Impersonation' | 'Other'
/** Uma imagem denunciada, com todas as denúncias dela juntas. `id` responde a todas. */
export interface ReportedImage { id: string; name: string; isCrest: boolean; imageUrl: string | null; reports: number; reasons: ImageReportReason[]; firstReportedAt: string }
/** Assuntos dos avisos no celular. */
export type NotificationKind = 'GameListOpened' | 'ClubMembership' | 'VotingOpened'
/** `publicKey` nula: o servidor não tem as chaves de envio, e não há avisos. */
export interface NotificationSettings { publicKey: string | null; preferences: { kind: NotificationKind; enabled: boolean }[] }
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
/** Só os membros recebem. O contato escondido vem apenas para a diretoria. */
export interface ClubContact { pixKey: string | null; contact: string | null; isContactHidden: boolean }
export interface ClubSummary { id: string; profile: ClubProfile; crestUrl: string | null; memberCount: number; myRole: ClubRole | null; hasPendingRequest: boolean }
export interface Skill { id: string; name: string }
/** O tipo vale em todos os campeonatos individuais do clube. A nota só vem para a diretoria. */
export interface ClubMember { person: Person; role: ClubRole; kind: PlayerKind; positions: SportPosition[]; rating: number | null }
/** Seções que a diretoria pode desligar. */
export type ClubSection = 'Forum' | 'Bets' | 'Records'
export interface ClubDetails {
  id: string
  profile: ClubProfile
  contact: ClubContact
  crestUrl: string | null
  myId: string
  myRole: ClubRole
  members: ClubMember[]
  skills: Skill[]
  joinRequests: { id: string; person: Person }[]
  /** Convites esperando resposta; só a diretoria recebe. */
  invitations: { id: string; person: Person }[]
  hiddenSections: ClubSection[]
}
export interface PersonSkills {
  person: Person
  skills: { skillId: string; average: number | null; votes: number; myScore: number | null }[]
}

/** O que os companheiros veem de um jogador no campeonato. Sem cadastro, os dados pessoais são nulos. */
export interface PlayerProfile {
  person: Person
  kind: PlayerKind | null
  positions: SportPosition[]
  age: number | null
  weightKg: number | null
  heightCm: number | null
  preferredFoot: Laterality | null
  preferredHand: Laterality | null
  seasonAverage: number | null
  ratedGames: number
}
export interface SeasonProfiles { seasonName: string | null; usesFeet: boolean; hiddenGames: number; players: PlayerProfile[] }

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
export interface ChampionshipSummary { id: string; clubId: string; name: string; modality: Modality }
/** Membro do clube, visto no campeonato. */
export interface ChampionshipPlayer {
  person: Person
  kind: PlayerKind
  positions: SportPosition[]
  rating: number | null
  partnerId: string | null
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
  players: ChampionshipPlayer[]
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
  positions: SportPosition[]
  rating: number | null
  /** Informados no placar, como as assistências e os cartões; zero também quando ninguém informou. */
  goals: number
  assists: number
  yellowCards: number
  redCards: number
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
  kind: TournamentKind
  /** Nula: outro esporte ou jogo, em `sport`. */
  modality: Modality | null
  sport: string | null
  /** Só vale para outros esportes; nas modalidades, a API usa a regra delas. */
  allowsDraw: boolean
  isPublic: boolean
  description: string | null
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
  kind: TournamentKind
  modality: Modality | null
  sport: string | null
  format: TournamentFormat
  status: TournamentStatus
  isPublic: boolean
  startsOn: string
  endsOn: string
  competitors: number
  myRole: TournamentRole
}
export interface StandingLine {
  place: number
  entrantId: string
  points: number
  games: number
  wins: number
  draws: number
  losses: number
  scoreFor: number
  scoreAgainst: number
  difference: number
}
/** O que um jogador fez num jogo. No jogo individual, `playerId` é o id do nome na lista. */
export interface PlayerStats {
  playerId: string
  goals: number
  assists: number
  yellowCards: number
  redCards: number
}
/** Soma dos jogos de uma pessoa no campeonato individual. */
export interface PlayerStatsRow {
  person: Person
  games: number
  goals: number
  assists: number
  yellowCards: number
  redCards: number
}
export interface Fixture {
  id: string
  isKnockout: boolean
  round: number
  slot: number
  group: number | null
  homeId: string | null
  awayId: string | null
  playsAt: string | null
  homeScore: number | null
  awayScore: number | null
  homePenalties: number | null
  awayPenalties: number | null
  winnerId: string | null
  /** Os gols podem não somar o placar: informar é opcional. */
  stats: PlayerStats[]
}
/** Quem disputa: uma equipe, uma pessoa ou um clube. Convites e pedidos só vêm para quem organiza e para o interessado. */
export interface Entrant {
  id: string
  status: EntrantStatus
  name: string
  color: string | null
  imageUrl: string | null
  /** Responsável pela equipe. */
  captain: Person | null
  /** A pessoa inscrita ou o responsável. Nulo para quem está só pelo nome. */
  personId: string | null
  clubId: string | null
  group: number | null
  /** Eu respondo por esta inscrição. */
  isMine: boolean
  /** Sem `person`, é alguém que está só pelo nome. */
  players: { id: string; name: string; person: Person | null }[]
}
export interface TournamentDetails {
  id: string
  /** Clube dono do campeonato interno. Nulo no aberto. */
  club: { id: string; name: string } | null
  settings: TournamentSettings
  status: TournamentStatus
  myId: string
  isOrganizer: boolean
  canDelete: boolean
  creatorId: string | null
  organizers: Person[]
  championId: string | null
  entrants: Entrant[]
  standings: { group: number | null; lines: StandingLine[] }[]
  fixtures: Fixture[]
  /** Membros para as equipes do campeonato interno; só a diretoria recebe. */
  candidates: { person: Person; age: number | null }[]
}

/** Resenha: tópicos e enquetes do clube. */
export interface TopicSummary {
  id: string
  title: string
  author: Person
  createdAt: string
  lastActivityAt: string
  isPoll: boolean
  comments: number
  likes: number
  likedByMe: boolean
}
export interface TopicComment {
  id: string
  author: Person
  text: string
  createdAt: string
  likes: number
  likedByMe: boolean
  canDelete: boolean
}
export interface TopicDetails {
  id: string
  title: string
  body: string | null
  author: Person
  createdAt: string
  likes: number
  likedByMe: boolean
  canDelete: boolean
  options: { id: string; text: string; votes: number }[]
  /** Meu voto na enquete. */
  myOptionId: string | null
  comments: TopicComment[]
}

/** Apostas em pontos fictícios. */
export type BetMarketKind = 'Friendly' | 'Season'
export type BetMarketStatus = 'Open' | 'Closed' | 'Settled' | 'Refunded'
export interface BetOption { key: string; label: string; stake: number; bettors: number }
export interface BetMarket {
  kind: BetMarketKind
  /** Id do amistoso ou da temporada. */
  id: string
  title: string
  subtitle: string
  closesAt: string | null
  status: BetMarketStatus
  pool: number
  options: BetOption[]
  mine: { pick: string; amount: number; payout: number | null } | null
  winningKeys: string[]
}
export interface ClubBets {
  available: number
  markets: BetMarket[]
  bettors: { person: Person; balance: number; hits: number }[]
}

/** Recordes do clube. */
export interface RecordSeason { championshipId: string; championshipName: string; seasonId: string; seasonName: string; startsOn: string }
export interface RecordMark { id: string; person: Person; value: number; seasonId: string | null; date: string | null }
export interface ClubRecord { id: string; title: string; marks: RecordMark[] }
export interface ClubRecords { canManage: boolean; seasons: RecordSeason[]; records: ClubRecord[] }


/** Pagamentos do clube. A diretoria recebe tudo; o membro, só o que é dele. */
export type LedgerKind = 'Opening' | 'Payment' | 'Adjustment' | 'GuestGame'
export interface Billing { startsOn: string; noticeDays: number; regularPrice: number; guestPrice: number }
/** `billing` nula enquanto a diretoria não liga a cobrança. */
export interface BilledChampionship { id: string; name: string; billing: Billing | null }
export interface SheetRow {
  person: Person
  /** Saldo que veio dos meses anteriores. */
  opening: number
  paid: number
  adjustments: number
  /** Jogos do mês em outros campeonatos do clube. */
  otherGames: number
  charges: { gameDayId: string; amount: number; isLate: boolean; isManual: boolean }[]
  closing: number
  /** Quanto falta para cobrir o mês, contando os jogos que ainda vão acontecer. */
  due: number
}
export interface MonthSheet {
  month: string
  games: { id: string; date: string; status: GameDayStatus }[]
  upcomingGames: number
  rows: SheetRow[]
}
export interface GuestAccount { person: Person; balance: number; openGames: string[]; older: number }
export interface OpeningBalance { personId: string; amount: number; note: string | null }
export interface ExpenseSplit {
  id: string
  title: string
  date: string
  total: number
  /** Quantas pessoas dividem. O membro recebe só a própria parte em `shares`. */
  people: number
  shares: { person: Person; amount: number; isPaid: boolean }[]
}
export interface ClubFinance {
  canManage: boolean
  myBalance: number
  championships: BilledChampionship[]
  championshipId: string | null
  sheet: MonthSheet | null
  guests: GuestAccount[]
  /** Mensalistas de hoje em algum campeonato do clube. */
  regularIds: string[]
  openings: OpeningBalance[]
  splits: ExpenseSplit[]
}
export interface Statement {
  person: Person
  balance: number
  /** Da mais nova para a mais antiga. `entryId` só nos lançamentos, que a diretoria pode apagar. */
  lines: { date: string; description: string; note: string | null; amount: number; balance: number; entryId: string | null }[]
  /** Jogos em que a pessoa jogou, em qualquer campeonato do clube, do mais novo para o mais antigo. O placar e o saldo são do lado dela. */
  games: { id: string; date: string; championship: string; score: number | null; against: number | null; difference: number }[]
}
export interface GameCharges {
  gameDayId: string
  date: string
  status: GameDayStatus
  people: { person: Person; isRegular: boolean; price: number; isCharged: boolean; isLate: boolean; isManual: boolean }[]
}
