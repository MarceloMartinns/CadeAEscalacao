import Box from '@mui/material/Box'
import { Avatar } from '@tessera-ts/assets'
import type { ClubProfile } from '../api/types'
import { readableOn } from '../theme/brand'

interface ClubCrestProps {
  name: string
  /** Sem escudo, aparecem as iniciais. */
  crestUrl: string | null | undefined
  size: number
  /** Fundo e texto das iniciais. */
  background: string
  text: string
  borderColor?: string
}

/** Escudo inteiro sobre fundo branco, ou as iniciais do clube. É só visual: o nome fica ao lado. */
export function ClubCrest({ name, crestUrl, size, background, text, borderColor }: ClubCrestProps) {
  return (
    // O avatar corta a imagem para preencher o quadro; o escudo precisa aparecer inteiro, longe dos cantos arredondados.
    <Box sx={{ display: 'flex', flexShrink: 0, '& img': { objectFit: 'contain', boxSizing: 'border-box', p: '8%' } }}>
      <Avatar
        name={name} src={crestUrl ?? undefined} decorative size={size} variant="rounded" borderRadius={size / 4} fontSize={Math.round(size * 0.38)} fontWeight={700}
        backgroundColor={crestUrl ? '#FFFFFF' : background} textColor={crestUrl ? '#111111' : text}
        borderColor={borderColor} borderWidth={borderColor && (size < 36 ? 2 : 3)}
      />
    </Box>
  )
}

/** Escudo do clube com a borda na segunda cor; sem escudo, as iniciais ficam nas cores dele. */
export function ClubAvatar({ club, size = 44 }: { club: { profile: ClubProfile; crestUrl: string | null }; size?: number }) {
  const [primary, secondary = primary] = club.profile.colors
  return <ClubCrest name={club.profile.name} crestUrl={club.crestUrl} size={size} background={primary} text={readableOn(primary)} borderColor={secondary} />
}
