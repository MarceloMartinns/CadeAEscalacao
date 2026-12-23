import Box from '@mui/material/Box'
import { Avatar, Typography } from '@tessera-ts/assets'
import type { RankingRow } from '../../api/types'
import { PlayerButton, type ProfileScope } from '../../components/PlayerProfile'
import { formatPercent } from '../../lib/format'
import { medalColors } from '../../theme/tessera'
import { MedalEngraving } from './MedalEngraving'

/** Os três primeiros lugares em destaque, acima da tabela: ouro, prata e bronze. Quem divide a posição tem a mesma cor. */
export function Podium({ rows, scope }: { rows: RankingRow[]; scope: ProfileScope }) {
  const first = rows.filter((row) => row.place <= 3)
  // Com quase todos empatados, no começo da temporada, o destaque não diz nada.
  if (rows.length < 4 || first.length > 6) return null
  return (
    <Box component="ol" aria-label="Três primeiros" sx={{ listStyle: 'none', m: 0, p: 0, display: 'grid', gap: 1.5, gridTemplateColumns: { xs: '1fr', sm: 'repeat(3, 1fr)' } }}>
      {first.map((row) => {
        const { from, to, border, text } = medalColors[row.place - 1]
        return (
          <Box
            component="li"
            key={row.person.id}
            sx={{ position: 'relative', overflow: 'hidden', display: 'flex', gap: 1.5, alignItems: 'center', p: 2, minHeight: 66, borderRadius: 3, border: `1px solid ${border}`, background: `linear-gradient(135deg, ${from}, ${to})` }}
          >
            <MedalEngraving place={row.place} />
            <Avatar name={row.person.name} src={row.person.photoUrl ?? undefined} size={44} decorative backgroundColor="#FFFFFF" textColor={text} />
            {/* O espaço à direita é do número gravado. */}
            <Box sx={{ position: 'relative', flex: 1, minWidth: 0, pr: 7 }}>
              <PlayerButton scope={scope} person={row.person}><Typography component="span" fontWeight={700} textColor={text}>{row.person.name}</Typography></PlayerButton>
              <Typography fontSize={14} textColor={text}>{row.points} pontos · {formatPercent(row.performance)}</Typography>
            </Box>
          </Box>
        )
      })}
    </Box>
  )
}
