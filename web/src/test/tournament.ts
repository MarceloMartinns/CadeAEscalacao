import type { Entrant, Fixture, Person, TournamentDetails, TournamentSettings, TournamentSummary } from '../api/types'
import { ana } from './fixtures'

/** Campeonatos fictícios: por padrão, um aberto, público e por equipes, visto por quem organiza. */

export const tournamentSettings = (change: Partial<TournamentSettings> = {}): TournamentSettings => ({
  name: 'Copa do Bairro', kind: 'Teams', modality: 'Futsal', sport: null, allowsDraw: true, isPublic: true, description: null, format: 'League',
  scoring: { win: 3, draw: 1, loss: 0, tieBreakWin: null, tieBreakLoss: null }, startsOn: '2026-08-01', endsOn: '2026-11-30', doubleRound: false, groupCount: 2, qualifiersPerGroup: 2,
  ...change,
})

export const tournamentSummary = (change: Partial<TournamentSummary> = {}): TournamentSummary => ({
  id: 't1', name: 'Copa do Bairro', kind: 'Teams', modality: 'Futsal', sport: null, format: 'League', status: 'Registration', isPublic: true,
  startsOn: '2026-08-01', endsOn: '2026-11-30', competitors: 1, myRole: 'None', ...change,
})

export const entrant = (id: string, name: string, change: Partial<Entrant> = {}): Entrant => ({
  id, status: 'Accepted', name, color: null, imageUrl: null, captain: null, personId: null, clubId: null, group: null, isMine: false, players: [], ...change,
})

/** Equipe com responsável, que também joga, e outros jogadores. */
export const teamEntrant = (id: string, name: string, captain: Person | null, players: Person[], change: Partial<Entrant> = {}): Entrant => entrant(id, name, {
  color: '#1D4ED8', captain, personId: captain?.id ?? null, players: players.map((p) => ({ id: `${id}-${p.id}`, name: p.name, person: p })), ...change,
})

export const fixture = (homeId: string, awayId: string, change: Partial<Fixture> = {}): Fixture => ({
  id: 'x1', isKnockout: false, round: 1, slot: 0, group: null, homeId, awayId, playsAt: null, homeScore: null, awayScore: null, homePenalties: null, awayPenalties: null, winnerId: null, stats: [], ...change,
})

export const tournament = (change: Partial<TournamentDetails> = {}, settings: Partial<TournamentSettings> = {}): TournamentDetails => ({
  id: 't1', club: null, settings: tournamentSettings(settings), status: 'Registration', myId: ana.id, isOrganizer: true, canDelete: true, creatorId: ana.id, organizers: [ana],
  championId: null, entrants: [], standings: [], fixtures: [], candidates: [], ...change,
})
