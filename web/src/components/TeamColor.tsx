import Box from '@mui/material/Box'

/** Bolinha com uma cor (camisa da equipe, cor do clube); o texto ao lado já diz qual é. */
export function TeamColor({ color }: { color: string }) {
  return <Box component="span" aria-hidden sx={{ display: 'inline-block', width: 14, height: 14, flexShrink: 0, borderRadius: '50%', bgcolor: color, border: '1px solid rgba(0,0,0,.35)' }} />
}
