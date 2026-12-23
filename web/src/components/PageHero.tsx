import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Avatar, Breadcrumbs, Button, Chip, IconButton, Typography, type BreadcrumbItem } from '@tessera-ts/assets'
import { TemplateIcon, type TemplateIconName } from '@tessera-ts/templates'
import type { SxProps } from '@mui/material/styles'
import type { ReactNode } from 'react'
import { useBrand, type Brand } from '../theme/brand'
import { ClubCrest } from './ClubAvatar'

interface PageHeroProps {
  title: string
  subtitle?: ReactNode
  icon?: TemplateIconName | 'club'
  crestUrl?: string | null
  badges?: ReactNode
  actions?: ReactNode
  /** Botão pequeno no canto de cima, ao lado do caminho. */
  corner?: ReactNode
  breadcrumbs?: BreadcrumbItem[]
}

/** Campo na cor do texto. A cor de fundo fecha do lado do texto, para o contraste não depender das linhas. */
function pitch({ background, text }: Brand['hero']) {
  const field = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1600 900" preserveAspectRatio="xMidYMid slice"><path fill="${text}" fill-opacity=".06" d="M0 0h200v900H0zM400 0h200v900H400zM800 0h200v900H800zM1200 0h200v900h-200z"/><g fill="none" stroke="${text}" stroke-opacity=".35" stroke-width="4"><path d="M60 50h1480v800H60zM800 50v800M60 250h230v400H60M1540 250h-230v400h230M60 350h90v200H60M1540 350h-90v200h90"/><circle cx="800" cy="450" r="130"/></g></svg>`
  return `linear-gradient(90deg, ${background} 35%, ${background}8C 100%), url("data:image/svg+xml,${encodeURIComponent(field)}")`
}

interface HeroSurfaceProps { hero: Brand['hero']; component?: 'header' | 'div'; sx: SxProps; children: ReactNode }

/** Fundo do topo: a cor principal com o campo e, embaixo, uma faixa com as outras cores do clube. */
export function HeroSurface({ hero, component = 'div', sx, children }: HeroSurfaceProps) {
  const { surface } = useBrand()
  return (
    <Box
      component={component}
      sx={{ overflow: 'hidden', borderRadius: 4, border: `1px solid ${surface.line}`, color: hero.text, bgcolor: hero.background, backgroundImage: pitch(hero), backgroundSize: 'cover', backgroundPosition: 'center' }}
    >
      <Box sx={sx}>{children}</Box>
      {hero.stripes.length > 0 && (
        <Stack direction="row" aria-hidden sx={{ height: 8 }}>
          {hero.stripes.map((color) => <Box key={color} sx={{ flex: 1, bgcolor: color }} />)}
        </Stack>
      )}
    </Box>
  )
}

/** Topo da tela sobre o gramado: caminho, título, dados curtos e a ação principal. */
export function PageHero({ title, subtitle, icon, crestUrl, badges, actions, corner, breadcrumbs }: PageHeroProps) {
  const { hero } = useBrand()
  return (
    <Box sx={{ mb: 2.5 }}>
      <HeroSurface hero={hero} component="header" sx={{ p: { xs: 2.5, sm: 3.5 } }}>
        {breadcrumbs && (
          <Stack direction="row" sx={{ mb: 2, gap: 2, alignItems: 'center', justifyContent: 'space-between' }}>
            <Breadcrumbs items={breadcrumbs} fontSize={14} linkColor={hero.subtitle} currentColor={hero.text} separatorColor={hero.subtitle} />
            {corner}
          </Stack>
        )}
        <Stack direction="row" sx={{ gap: 2, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between' }}>
          <Stack direction="row" sx={{ gap: 2, alignItems: 'center', flex: '1 1 260px', minWidth: 0 }}>
            {icon === 'club' && <ClubCrest name={title} crestUrl={crestUrl} size={60} background={hero.text} text={hero.background} />}
            {icon && icon !== 'club' && (
              <Avatar name={title} decorative size={60} variant="rounded" borderRadius={16} backgroundColor={hero.text} textColor={hero.background} icon={<TemplateIcon name={icon} size={30} />} />
            )}
            <Box sx={{ minWidth: 0 }}>
              <Stack direction="row" sx={{ columnGap: 1.5, rowGap: 0.5, flexWrap: 'wrap', alignItems: 'center' }}>
                <Typography component="h1" fontSize={28} fontWeight={700}>{title}</Typography>
                {badges}
              </Stack>
              {subtitle && <Typography fontSize={15} textColor={hero.subtitle}>{subtitle}</Typography>}
            </Box>
          </Stack>
          {actions && <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>{actions}</Stack>}
        </Stack>
      </HeroSurface>
    </Box>
  )
}

/** Etiqueta sobre o topo, com as cores dele invertidas. */
export function HeroChip({ label, danger }: { label: string; danger?: boolean }) {
  const { hero } = useBrand()
  return <Chip label={label} {...(danger ? { backgroundColor: '#FFFFFF', textColor: '#B91C1C' } : { backgroundColor: hero.text, textColor: hero.background })} />
}

/** Botão só com ícone sobre o topo, com as cores dele invertidas. */
export function HeroIconButton({ icon, label, onClick }: { icon: TemplateIconName; label: string; onClick: () => void }) {
  const { hero } = useBrand()
  return <IconButton icon={<TemplateIcon name={icon} size="inherit" />} label={label} variant="filled" color={hero.text} iconColor={hero.background} onClick={onClick} />
}

/** Botão principal sobre o topo, com as cores dele invertidas para se destacar. */
export function HeroButton({ onClick, children }: { onClick: () => void; children: ReactNode }) {
  const { hero } = useBrand()
  return <Button onClick={onClick} backgroundColor={hero.text} textColor={hero.background} hover={{ backgroundColor: hero.subtitle, textColor: hero.background }}>{children}</Button>
}
