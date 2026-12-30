import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Alert, NumberField, Tabs, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { countOf } from '../lib/labels'
import { statInfo, statOf, statsProblems, totalOf, type ScoringTeam, type StatKey, type Stats } from '../lib/stats'

interface Props { teams: ScoringTeam[]; value: Stats; onChange: (stats: Stats) => void }

/** Gols, assistências e cartões, opcionais: uma aba para cada um, com um contador por jogador. */
export function StatsFields({ teams, value, onChange }: Props) {
  const [tab, setTab] = useState<StatKey>('goals')
  const info = statInfo.find((s) => s.key === tab)!
  const isCard = info.max !== undefined
  // Gol e assistência só existem para quem marcou; cartão, para os dois times.
  const shown = teams.filter((team) => team.players.length > 0 && (isCard || team.score || totalOf(team, value, tab) > 0))
  const problems = statsProblems(teams, value)

  const status = (team: ScoringTeam) => {
    const total = totalOf(team, value, tab)
    if (isCard) return total === 0 ? 'Nenhum' : countOf(total, info.units)
    if (total > (team.score ?? 0)) return `Passou do placar: ${total} de ${team.score ?? 0}`
    return `${total} de ${team.score} com ${tab === 'goals' ? 'autor' : 'assistência'}`
  }
  /** O botão "+" para no que ainda cabe no placar. */
  const limit = (team: ScoringTeam, playerId: string) => {
    const count = statOf(value, playerId, tab)
    if (info.max !== undefined) return info.max
    const score = team.score ?? 0
    const other = statOf(value, playerId, tab === 'goals' ? 'assists' : 'goals')
    return Math.max(count, Math.min(count + score - totalOf(team, value, tab), score - other))
  }

  return (
    <Box component="section" aria-label="Gols, assistências e cartões">
      <Typography component="h3" fontSize={17} fontWeight={700}>Gols, assistências e cartões (opcional)</Typography>
      <Box sx={{ mt: 1 }}>
        <Tabs
          aria-label="O que informar" variant="scrollable" value={tab} onChange={(key) => setTab(key as StatKey)}
          items={statInfo.map(({ key, title }) => {
            const total = teams.reduce((sum, team) => sum + totalOf(team, value, key), 0)
            return { value: key, label: total > 0 ? `${title} (${total})` : title, panelId: 'painel-placar' }
          })}
        />
      </Box>
      <div aria-live="polite">
        {problems.length > 0 && <Box sx={{ mt: 1.5 }}><Alert severity="error">{problems.map((text) => <div key={text}>{text}</div>)}</Alert></Box>}
      </div>
      <Box id="painel-placar" role="tabpanel" aria-label={info.title} sx={{ mt: 1.5 }}>
        <Typography fontSize={14} textColor="text.secondary">
          {shown.length === 0 ? 'Preencha o placar para ver os jogadores.'
            : tab === 'goals' ? 'Informe quantos cada um fez. O que faltar fica sem autor, como o gol contra.'
            : tab === 'assists' ? 'Quem deu o passe para o gol. Nem todo gol tem assistência.'
            : tab === 'yellowCards' ? 'Até 2 por jogador.' : 'No máximo 1 por jogador. Conte aqui também o que veio do segundo amarelo.'}
        </Typography>
        {shown.map((team) => {
          const isOver = !isCard && totalOf(team, value, tab) > (team.score ?? 0)
          return (
            <Box key={team.name} role="group" aria-label={team.name} sx={{ mt: 2 }}>
              <Stack direction="row" sx={{ pb: 0.5, gap: 1, flexWrap: 'wrap', alignItems: 'baseline', justifyContent: 'space-between', borderBottom: '1px solid', borderColor: 'divider' }}>
                <Typography component="h4" fontWeight={700}>{team.name}</Typography>
                <span role="status">
                  <Typography component="span" fontSize={14} fontWeight={isOver ? 700 : 500} textColor={isOver ? 'error.main' : 'text.secondary'}>{status(team)}</Typography>
                </span>
              </Stack>
              {team.players.map((player) => {
                const count = statOf(value, player.id, tab)
                return (
                  <Stack key={player.id} direction="row" sx={{ py: 0.75, gap: 2, alignItems: 'center', justifyContent: 'space-between' }}>
                    <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}><Typography fontWeight={count > 0 ? 700 : 500}>{player.name}</Typography></Box>
                    <Box sx={{ flexShrink: 0 }}>
                      <NumberField
                        key={tab} label={`${info.many} de ${player.name}`} hideLabel size="small" width={136} fullWidth={false} min={0} max={limit(team, player.id)} value={count}
                        decrementLabel={`${info.less} de ${player.name}`} incrementLabel={`${info.more} de ${player.name}`}
                        onChange={(next) => onChange({ ...value, [player.id]: { ...value[player.id], [tab]: next ?? 0 } })}
                      />
                    </Box>
                  </Stack>
                )
              })}
            </Box>
          )
        })}
      </Box>
    </Box>
  )
}
