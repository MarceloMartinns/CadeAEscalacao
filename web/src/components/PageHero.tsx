import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Avatar, Breadcrumbs, Button, Typography, type BreadcrumbItem } from '@tessera-ts/assets'
import { TemplateIcon, type TemplateIconName } from '@tessera-ts/templates'
import type { ReactNode } from 'react'
import { green } from '../theme/tessera'

interface PageHeroProps {
  title: string
  subtitle?: ReactNode
  icon?: TemplateIconName | 'club'
  badges?: ReactNode
  actions?: ReactNode
  breadcrumbs?: BreadcrumbItem[]
}

/** O verde fecha do lado do texto, para o contraste não depender das linhas do campo. */
const pitch = 'linear-gradient(90deg, #14532D 35%, rgba(20, 83, 45, .55) 100%), url(/campo.svg)'

/** Topo da tela sobre o gramado: caminho, título, dados curtos e a ação principal. */
export function PageHero({ title, subtitle, icon, badges, actions, breadcrumbs }: PageHeroProps) {
  return (
    <Box
      component="header"
      sx={{ mb: 2.5, p: { xs: 2.5, sm: 3.5 }, borderRadius: 4, color: '#FFFFFF', bgcolor: green.dark, backgroundImage: pitch, backgroundSize: 'cover', backgroundPosition: 'center' }}
    >
      {breadcrumbs && (
        <Box sx={{ mb: 2 }}>
          <Breadcrumbs items={breadcrumbs} fontSize={14} linkColor="#DCFCE7" currentColor="#FFFFFF" separatorColor="#DCFCE7" />
        </Box>
      )}
      <Stack direction="row" sx={{ gap: 2, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between' }}>
        <Stack direction="row" sx={{ gap: 2, alignItems: 'center', flex: '1 1 260px', minWidth: 0 }}>
          {icon && (
            <Avatar
              name={title} decorative size={60} variant="rounded" borderRadius={16} backgroundColor="#FFFFFF" textColor={green.dark} fontSize={22} fontWeight={700}
              icon={icon === 'club' ? undefined : <TemplateIcon name={icon} size={30} />}
            />
          )}
          <Box sx={{ minWidth: 0 }}>
            <Stack direction="row" sx={{ columnGap: 1.5, rowGap: 0.5, flexWrap: 'wrap', alignItems: 'center' }}>
              <Typography component="h1" fontSize={28} fontWeight={700}>{title}</Typography>
              {badges}
            </Stack>
            {subtitle && <Typography fontSize={15} textColor="#DCFCE7">{subtitle}</Typography>}
          </Box>
        </Stack>
        {actions && <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>{actions}</Stack>}
      </Stack>
    </Box>
  )
}

/** Botão principal sobre o gramado: branco, para se destacar do verde. */
export function HeroButton({ onClick, children }: { onClick: () => void; children: ReactNode }) {
  return <Button onClick={onClick} backgroundColor="#FFFFFF" textColor={green.dark} hover={{ backgroundColor: green.soft, textColor: green.dark }}>{children}</Button>
}
