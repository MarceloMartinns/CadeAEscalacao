import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { NumberField, Typography } from '@tessera-ts/assets'
import { exceedsScore, goalsOf, type Goals, type ScoringTeam } from '../lib/goals'

interface Props { teams: ScoringTeam[]; value: Goals; onChange: (goals: Goals) => void }

/** Quem fez os gols, opcional: um contador por jogador, só dos times que marcaram. */
export function ScorersFields({ teams, value, onChange }: Props) {
  const scoring = teams.filter((team) => team.players.length > 0 && (team.score || goalsOf(team, value) > 0))
  return (
    <Box component="section" aria-label="Quem fez os gols">
      <Typography component="h3" fontSize={17} fontWeight={700}>Quem fez os gols (opcional)</Typography>
      <Typography fontSize={14} textColor="text.secondary">
        {scoring.length > 0 ? 'Informe quantos cada um fez. O que faltar fica sem autor, como o gol contra.' : 'Preencha o placar para ver os jogadores.'}
      </Typography>
      {scoring.map((team) => {
        const total = goalsOf(team, value)
        const left = Math.max(0, (team.score ?? 0) - total)
        const isOver = exceedsScore(team, value)
        return (
          <Box key={team.name} role="group" aria-label={team.name} sx={{ mt: 2 }}>
            <Stack direction="row" sx={{ pb: 0.5, gap: 1, flexWrap: 'wrap', alignItems: 'baseline', justifyContent: 'space-between', borderBottom: '1px solid', borderColor: 'divider' }}>
              <Typography component="h4" fontWeight={700}>{team.name}</Typography>
              <span role="status">
                <Typography component="span" fontSize={14} fontWeight={isOver ? 700 : 500} textColor={isOver ? 'error.main' : 'text.secondary'}>
                  {isOver ? `Passou do placar: ${total} de ${team.score ?? 0}` : `${total} de ${team.score} com autor`}
                </Typography>
              </span>
            </Stack>
            {team.players.map((player) => {
              const count = value[player.id] ?? 0
              return (
                <Stack key={player.id} direction="row" sx={{ py: 0.75, gap: 2, alignItems: 'center', justifyContent: 'space-between' }}>
                  <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}><Typography fontWeight={count > 0 ? 700 : 500}>{player.name}</Typography></Box>
                  <Box sx={{ flexShrink: 0 }}>
                    <NumberField
                      label={`Gols de ${player.name}`} hideLabel size="small" width={136} fullWidth={false} min={0} max={count + left} value={count}
                      decrementLabel={`Tirar gol de ${player.name}`} incrementLabel={`Mais um gol de ${player.name}`} onChange={(goals) => onChange({ ...value, [player.id]: goals ?? 0 })}
                    />
                  </Box>
                </Stack>
              )
            })}
          </Box>
        )
      })}
    </Box>
  )
}
