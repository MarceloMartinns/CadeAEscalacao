import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Avatar, ButtonBase, Typography } from '@tessera-ts/assets'
import type { ReactNode } from 'react'
import { useBrand } from '../theme/brand'

/** Cartões lado a lado, quantos couberem na largura. */
export function ItemCards({ label, min = 280, children }: { label: string; min?: number; children: ReactNode }) {
  return <Box component="ul" aria-label={label} sx={{ listStyle: 'none', m: 0, p: 0, display: 'grid', gap: 1.5, gridTemplateColumns: `repeat(auto-fill, minmax(min(${min}px, 100%), 1fr))` }}>{children}</Box>
}

interface ItemCardProps {
  children: ReactNode
  /** Mostra a foto ou as iniciais à esquerda. */
  person?: { name: string; photoUrl?: string | null }
  /** Valor e botões, à direita. */
  end?: ReactNode
  /** Com ela, o cartão inteiro é clicável; os botões de `end` continuam funcionando sozinhos. */
  onOpen?: () => void
}

/** Cartão com borda, que ganha a cor do clube ao passar o mouse ou navegar pelo teclado. */
export function ItemCard({ children, person, end, onOpen }: ItemCardProps) {
  const { main, soft, surface } = useBrand()
  const content = (
    <Stack direction="row" sx={{ gap: 1.25, alignItems: 'center', minWidth: 0 }}>
      {person && <Avatar name={person.name} src={person.photoUrl ?? undefined} size={38} fontSize={14} decorative />}
      <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>{children}</Box>
    </Stack>
  )
  return (
    <Stack
      component="li" direction="row"
      sx={{
        position: 'relative', px: 1.5, py: 1.25, gap: 1.5, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between',
        bgcolor: 'background.paper', border: '1px solid', borderColor: surface.line, borderRadius: '12px',
        transition: 'border-color .15s, box-shadow .15s', '@media (prefers-reduced-motion: reduce)': { transition: 'none' },
        '&:hover, &:focus-within': { borderColor: main, boxShadow: `0 0 0 3px ${soft}` },
        // A área de clique cobre o cartão; o que está em `end` fica por cima dela.
        '& .card-open': { position: 'static' },
        '& .card-open::after': { content: '""', position: 'absolute', inset: 0, borderRadius: '12px' },
      }}
    >
      <Box sx={{ flex: '1 1 150px', minWidth: 0 }}>
        {onOpen ? <ButtonBase className="card-open" aria-haspopup="dialog" textAlign="start" onClick={onOpen}>{content}</ButtonBase> : content}
      </Box>
      {end && <Stack direction="row" sx={{ position: 'relative', gap: 1, alignItems: 'center', ml: 'auto' }}>{end}</Stack>}
    </Stack>
  )
}

interface PersonCardProps extends Omit<ItemCardProps, 'children' | 'person'> {
  person: { name: string; photoUrl?: string | null }
  /** Linha menor, embaixo do nome. */
  detail?: ReactNode
}

/** Cartão de uma pessoa: foto, nome e uma linha de detalhe. */
export function PersonCard({ person, detail, ...card }: PersonCardProps) {
  return (
    <ItemCard person={person} {...card}>
      <Typography fontWeight={600}>{person.name}</Typography>
      {detail && <Typography fontSize={13} textColor="text.secondary">{detail}</Typography>}
    </ItemCard>
  )
}
