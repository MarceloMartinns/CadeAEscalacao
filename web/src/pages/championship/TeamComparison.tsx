import Box from '@mui/material/Box'
import { Table, Typography } from '@tessera-ts/assets'
import { useGet } from '../../api/client'
import type { ChampionshipDetails, ClubDetails, GameDayDetails, GameEntry, PersonSkills, SeasonProfiles, Side } from '../../api/types'
import { Async } from '../../components/Async'
import { seasonIdOn } from '../../components/PlayerProfile'
import { formatOverall, formatScore, overallOf } from '../../components/SkillProfile'
import { lateralityLabel, positionLabel } from '../../lib/labels'
import { SIDES, teamsOf } from '../../lib/teams'

interface Scope { day: GameDayDetails; championship?: ChampionshipDetails }

/** Dados do cadastro e das votações de quem está no jogo, na temporada dele. */
function useGamePlayers({ day, championship }: Scope) {
  const seasonId = championship && seasonIdOn(day.date, championship)
  return {
    club: useGet<ClubDetails>(`/api/clubs/${day.clubId}`),
    votes: useGet<PersonSkills[]>(`/api/clubs/${day.clubId}/votes`),
    // Espera o campeonato, para não buscar antes a temporada errada.
    season: useGet<SeasonProfiles>(championship ? `/api/championships/${day.championshipId}/profiles${seasonId ? `?seasonId=${seasonId}` : ''}` : null),
  }
}

/** Posição, pé, peso, idade e médias de um jogador, embaixo do nome dele. */
export function PlayerSummary({ entry, ...scope }: Scope & { entry: GameEntry }) {
  const { votes, season } = useGamePlayers(scope)
  const personId = entry.person?.id
  const profile = season.data?.players.find((p) => p.person.id === personId)
  const facts = [
    entry.positions.map((p) => positionLabel[p]).join('/'),
    profile?.preferredFoot && lateralityLabel[profile.preferredFoot],
    profile?.weightKg != null && `${profile.weightKg.toLocaleString('pt-BR')} kg`,
    profile?.age != null && `${profile.age} anos`,
    entry.person && !entry.person.hasAccount && 'sem cadastro',
  ].filter(Boolean)
  const scores = personId && votes.data && season.data && [
    `Média geral ${formatOverall(overallOf(votes.data.find((p) => p.person.id === personId)?.skills))}`,
    `Temporada ${formatOverall(profile?.seasonAverage ?? null)}`,
    entry.rating !== null && `Nota da diretoria ${entry.rating}`,
  ].filter(Boolean)
  return (
    <>
      {facts.length > 0 && <Typography fontSize={14} textColor="text.secondary">{facts.join(' · ')}</Typography>}
      {scores && <Typography fontSize={14} textColor="text.secondary">{scores.join(' · ')}</Typography>}
    </>
  )
}

/** Média de quem tem o dado; nula se ninguém tem. */
function averageOf(values: (number | null | undefined)[]) {
  const known = values.filter((value) => value != null)
  return known.length === 0 ? null : known.reduce((sum, value) => sum + value, 0) / known.length
}

/** Médias dos dois times lado a lado: idade, peso, altura e as habilidades que o clube avalia. */
export function TeamComparison({ sides, ...scope }: Scope & { sides: Record<Side, GameEntry[]> }) {
  const { club, votes, season } = useGamePlayers(scope)
  const teams = teamsOf(scope.day)
  return (
    <Async query={club}>{({ skills }) => <Async query={votes}>{(people) => <Async query={season}>{({ players }) => {
      const profilesOf = (side: Side) => sides[side].flatMap((e) => players.find((p) => p.person.id === e.person?.id) ?? [])
      const ratingsOf = (side: Side) => sides[side].flatMap((e) => people.find((p) => p.person.id === e.person?.id)?.skills ?? [])
      const row = (label: string, average: (side: Side) => number | null, format: (value: number) => string) => {
        const text = (side: Side) => { const value = average(side); return value === null ? '–' : format(value) }
        return { id: label, label, A: text('A'), B: text('B') }
      }
      const rows = [
        row('Idade', (side) => averageOf(profilesOf(side).map((p) => p.age)), (value) => `${formatScore(value)} anos`),
        row('Peso', (side) => averageOf(profilesOf(side).map((p) => p.weightKg)), (value) => `${formatScore(value)} kg`),
        row('Altura', (side) => averageOf(profilesOf(side).map((p) => p.heightCm)), (value) => `${(value / 100).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} m`),
        // O id evita confundir uma habilidade chamada "Peso" com o peso.
        ...skills.map((skill) => ({ ...row(skill.name, (side) => averageOf(ratingsOf(side).filter((r) => r.skillId === skill.id).map((r) => r.average)), formatScore), id: skill.id })),
      ]
      const known = (side: Side) => `${profilesOf(side).filter((p) => p.age !== null).length} de ${sides[side].length} (${teams[side].name})`
      return (
        // O `align` da coluna do Tessera perde para o padrão quando outra tabela já foi aberta; aqui ele tem mais prioridade.
        <Box sx={{ minWidth: 0, '& tr > * + *': { textAlign: 'center' } }}>
          <Typography component="h3" fontSize={16} fontWeight={700}>Médias dos times</Typography>
          <Table
            aria-label="Médias dos times" rows={rows} getRowId={(item) => item.id}
            columns={[
              { id: 'label', header: 'Média', field: 'label', rowHeader: true },
              ...SIDES.map((side) => ({ id: side, header: teams[side].name, field: side, align: 'center' as const, width: '32%', headerStyle: { textColor: teams[side].ink, fontWeight: 700 as const }, cellStyle: { fontWeight: 600 as const } })),
            ]}
          />
          <Box sx={{ mt: 1 }}><Typography fontSize={13} textColor="text.secondary">Idade, peso e altura contam só quem tem cadastro: {known('A')} e {known('B')}. As habilidades contam só quem já recebeu votos.</Typography></Box>
        </Box>
      )
    }}</Async>}</Async>}</Async>
  )
}
