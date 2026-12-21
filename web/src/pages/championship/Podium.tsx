import Box from '@mui/material/Box'
import { Avatar, Typography } from '@tessera-ts/assets'
import type { RankingRow } from '../../api/types'
import { PlayerButton, type ProfileScope } from '../../components/PlayerProfile'
import { formatPercent } from '../../lib/format'
import { medalColors } from '../../theme/tessera'

/** Os três primeiros em destaque, acima da tabela. Ouro, prata e bronze. */
export function Podium({ rows, scope }: { rows: RankingRow[]; scope: ProfileScope }) {
  if (rows.length < 4) return null
  return (
    <Box component="ol" aria-label="Três primeiros" sx={{ listStyle: 'none', m: 0, p: 0, display: 'grid', gap: 1.5, gridTemplateColumns: { xs: '1fr', sm: 'repeat(3, 1fr)' } }}>
      {rows.slice(0, 3).map((row, index) => {
        const { from, to, border, text } = medalColors[index]
        return (
          <Box
            component="li"
            key={row.person.id}
            sx={{ display: 'flex', gap: 1.5, alignItems: 'center', p: 2, borderRadius: 3, border: `1px solid ${border}`, background: `linear-gradient(135deg, ${from}, ${to})` }}
          >
            <Typography component="span" fontSize={26} fontWeight={700} textColor={text}>{row.place}º</Typography>
            <Avatar name={row.person.name} size={44} decorative backgroundColor="#FFFFFF" textColor={text} />
            <Box sx={{ minWidth: 0 }}>
              <PlayerButton scope={scope} person={row.person}><Typography component="span" fontWeight={700} textColor={text}>{row.person.name}</Typography></PlayerButton>
              <Typography fontSize={14} textColor={text}>{row.points} pontos · {formatPercent(row.performance)}</Typography>
            </Box>
          </Box>
        )
      })}
    </Box>
  )
}
