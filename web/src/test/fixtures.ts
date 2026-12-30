import type {
  ChampionshipDetails, ChampionshipPlayer, ClubDetails, ClubMember, ClubProfile, ClubRole, ClubSummary, Friendly, GameDayDetails, GameDaySummary, GameEntry, GameVoting, HomeFriendly, Me, NotificationSettings, Person,
  PlayerProfile, RankingRow, VotingEntry,
} from '../api/types'

/** Dados fictícios no formato da API. Cada função aceita só o que o teste quer mudar. */

export const person = (id: string, name: string): Person => ({ id, name, fullName: `${name} Teste`, photoUrl: null, hasAccount: true })

export const ana = person('p-ana', 'Ana')
export const bia = person('p-bia', 'Bia')
export const caio = person('p-caio', 'Caio')
export const davi = person('p-davi', 'Davi')
export const enzo = person('p-enzo', 'Enzo')
export const fabi = person('p-fabi', 'Fabi')

export const me: Me = {
  email: 'ana@example.com',
  personId: ana.id,
  photoUrl: null,
  profile: {
    firstName: 'Ana', lastName: 'Teste', nickname: 'Ana', weightKg: 60, heightCm: 170, birthDate: '1990-05-20',
    preferredFoot: 'Right', preferredHand: 'Left', modalities: ['Futsal'], positions: [],
  },
}

/** Avisos com as chaves de envio configuradas e todos os assuntos ligados. */
export const notificationSettings = (change: Partial<NotificationSettings> = {}): NotificationSettings => ({
  publicKey: 'BChaveDeTeste_-', preferences: [
    { kind: 'GameListOpened', enabled: true }, { kind: 'ClubMembership', enabled: true }, { kind: 'VotingOpened', enabled: true },
  ], ...change,
})

export const clubProfile = (change: Partial<ClubProfile> = {}): ClubProfile => ({
  name: 'Clube Aurora', nickname: 'Aurora', colors: ['#B91C1C', '#FACC15'], country: 'BR', region: 'Paraná', modalities: ['Futsal', 'Volleyball'], isPublic: true, ...change,
})

export const clubSummary = (role: ClubRole = 'President', profile = clubProfile()): ClubSummary => ({
  id: 'c1', profile, crestUrl: null, memberCount: 6, myRole: role, hasPendingRequest: false,
})

export const member = (who: Person, change: Partial<ClubMember> = {}): ClubMember => ({ person: who, role: 'Member', kind: 'Regular', positions: [], rating: null, ...change })

export const clubDetails = (role: ClubRole = 'President', profile = clubProfile()): ClubDetails => ({
  id: 'c1', profile, contact: { pixKey: null, contact: null, isContactHidden: false }, crestUrl: null, myId: ana.id, myRole: role, skills: [], joinRequests: [], invitations: [], hiddenSections: [], members: [member(ana, { role })],
})

const player = (who: Person): ChampionshipPlayer => ({ person: who, kind: 'Regular', positions: [{ modality: 'Futsal', position: 'RightAla' }], rating: null, partnerId: null })

export const championship = (change: Partial<ChampionshipDetails> = {}): ChampionshipDetails => ({
  id: 'k1', clubId: 'c1', clubName: 'Clube Aurora', isBoard: true, isPresident: true, myId: ana.id,
  settings: {
    name: 'Domingo', modality: 'Futsal', playersPerSide: 3, matchDay: 'Sunday', startTime: null, location: null,
    scoring: { win: 3, draw: 1, loss: 0, tieBreakWin: null, tieBreakLoss: null },
    substitutes: { order: 'SignUp', fixedFirst: true, recentGames: 10 },
    teamA: { name: null, color: null }, teamB: { name: null, color: null },
  },
  allowsDraw: true, players: [ana, bia, caio, davi, enzo, fabi].map(player), pairs: [], rotation: [ana.id],
  seasons: [{ id: 's1', name: 'Temporada 2026', startsOn: '2026-01-01', endsOn: '2026-12-31', ranking: { criteria: ['Points', 'Games', 'Difference'], minimumGames: 5 }, hasStarted: true }],
  ...change,
})

export const gameSummary = (change: Partial<GameDaySummary> = {}): GameDaySummary => ({
  id: 'g1', date: '2026-12-13', status: 'Finished', scoreA: 5, scoreB: 3, difference: 2, coachName: 'Ana', ...change,
})

export const gameEntry = (who: Person, change: Partial<GameEntry> = {}): GameEntry => ({
  id: `e-${who.name.toLowerCase()}`, person: who, kind: 'Regular', side: null, recentGames: 0, positions: [{ modality: 'Futsal', position: 'RightAla' }], rating: null, goals: 0, assists: 0, yellowCards: 0, redCards: 0, ...change,
})

/** Lista aberta com Ana de professora, Bia de dupla e mais três; quem vê é a diretoria. */
export const gameDay = (change: Partial<GameDayDetails> = {}, permissions: Partial<GameDayDetails['permissions']> = {}): GameDayDetails => ({
  id: 'g1', championshipId: 'k1', championshipName: 'Domingo', clubId: 'c1', date: '2026-12-20', status: 'ListOpen', capacity: 6, allowsDraw: true,
  teamA: { name: null, color: null }, teamB: { name: null, color: null },
  playing: [ana, bia, caio, davi].map((who) => gameEntry(who)), waiting: [], out: [], coachEntryId: 'e-ana', partnerEntryId: 'e-bia',
  scoreA: null, scoreB: null, difference: null, ...change,
  permissions: { isBoard: true, canManageList: true, canSetPartner: true, canAssignSides: true, canChooseSide: false, canSignUp: false, myEntryId: 'e-ana', ...permissions },
})

/** Ficha na temporada. Sem `change`, é de quem não tem cadastro nem votos. */
export const playerProfile = (who: Person, change: Partial<PlayerProfile> = {}): PlayerProfile => ({
  person: who, kind: 'Regular', positions: [{ modality: 'Futsal', position: 'RightAla' }], age: null, weightKg: null, heightCm: null, preferredFoot: null, preferredHand: null, seasonAverage: null, ratedGames: 0, ...change,
})

/** Amistoso aberto pelo clube, com vaga livre e ninguém na lista; quem vê é a diretoria. */
export const friendly = (change: Partial<Friendly> = {}): Friendly => ({
  id: 'f1', opponentClubId: null, opponentName: 'Bairro Novo', opponentCrestUrl: null, modality: 'Volleyball', playsAt: '2050-01-10T12:00:00Z', location: 'Quadra 2',
  maxPlayers: null, status: 'Scheduled', score: null, opponentScore: null, isHost: true, canManage: true, canAnswer: false, canAttend: true, canManageList: true,
  isGoing: null, going: [], waiting: [], notGoing: [], ...change,
})

export const homeFriendly = (change: Partial<HomeFriendly> = {}): HomeFriendly => ({
  id: 'f1', clubId: 'c1', clubName: 'Clube Aurora', opponentName: 'Bairro Novo', modality: 'Volleyball', playsAt: '2050-01-10T12:00:00Z', location: 'Quadra 2',
  status: 'Scheduled', isGoing: null, isWaiting: false, goingCount: 3, maxPlayers: 12, ...change,
})

export const rankingRow = (who: Person, place: number, change: Partial<RankingRow> = {}): RankingRow => ({
  place, person: who, isSubstitute: false, points: 3, games: 1, wins: 1, draws: 0, losses: 0, difference: 1, performance: 100, lastWin: '2026-12-13', recentResults: [], ...change,
})

const votingEntry = (who: Person, side: 'A' | 'B'): VotingEntry => ({ id: `e-${who.name.toLowerCase()}`, person: who, side, myScore: null, result: null })

/** Votação aberta em que Ana jogou e ainda não votou. */
export const voting = (change: Partial<GameVoting> = {}): GameVoting => ({
  isOpen: true, closesOn: '2026-12-20', canVote: true, hasVoted: false, ballots: 0, myEntryId: 'e-ana', myBestEntryId: null, myWorstEntryId: null,
  entries: [votingEntry(ana, 'A'), votingEntry(bia, 'A'), votingEntry(caio, 'B'), votingEntry(davi, 'B')], ...change,
})
