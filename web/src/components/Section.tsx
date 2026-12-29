import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Avatar, ButtonBase, Card, Typography } from '@tessera-ts/assets'
import { TemplateIcon, type TemplateIconName } from '@tessera-ts/templates'
import type { ReactNode } from 'react'
import { useBrand, type Brand } from '../theme/brand'

interface SectionProps {
  title: string
  /** Um ícone do Tessera ou `$`, que ele não tem. */
  icon?: TemplateIconName | '$'
  description?: ReactNode
  actions?: ReactNode
  children: ReactNode
}

/** Painel da página: título, explicação curta e botões no topo; conteúdo embaixo. */
export function Section({ title, icon, description, actions, children }: SectionProps) {
  const { surface } = useBrand()
  return (
    <Box component="section" sx={{ mb: 2.5, minWidth: 0 }}>
      <Card padding={0} borderRadius={16}>
        <Stack direction="row" sx={{ px: 2.5, py: 2, gap: 1.5, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between', borderBottom: `1px solid ${surface.line}` }}>
          <Stack direction="row" sx={{ gap: 1.5, alignItems: 'center', flex: '1 1 220px', minWidth: 0 }}>
            {icon && <IconTile icon={icon} />}
            <Box sx={{ minWidth: 0 }}>
              <Typography component="h2" fontSize={17} fontWeight={700}>{title}</Typography>
              {description && <Typography fontSize={14} textColor="text.secondary">{description}</Typography>}
            </Box>
          </Stack>
          {actions && <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>{actions}</Stack>}
        </Stack>
        <Box sx={{ p: 2.5 }}>{children}</Box>
      </Card>
    </Box>
  )
}

/** Ícone num quadrado claro, com a cor da identidade. */
function IconTile({ icon }: { icon: TemplateIconName | '$' }) {
  const { soft, main } = useBrand()
  return <Avatar name="" decorative size={40} variant="rounded" borderRadius={10} backgroundColor={soft} textColor={main} icon={icon === '$' ? <Box component="span" sx={{ fontSize: 22, fontWeight: 700, lineHeight: 1 }}>$</Box> : <TemplateIcon name={icon} size="small" />} />
}

interface LinkCardProps {
  href: string
  title: string
  subtitle?: ReactNode
  /** Ícone à esquerda. Sem ele, aparecem as iniciais do título. */
  icon?: TemplateIconName
  /** Desenho próprio à esquerda (ex.: a data do jogo). */
  start?: ReactNode
  children?: ReactNode
}

/** Cartão que leva a outra tela. Ele inteiro é o link. */
export function LinkCard({ href, title, subtitle, icon, start, children }: LinkCardProps) {
  const { surface, main, light } = useBrand()
  return (
    <Card href={href} padding={16} backgroundColor={surface.soft} hover={{ borderColor: main, backgroundColor: light }}>
      <Stack direction="row" sx={{ gap: 1.75, alignItems: 'center' }}>
        {start ?? (icon ? <IconTile icon={icon} /> : <Avatar name={title} decorative size={44} variant="rounded" borderRadius={12} />)}
        <Box sx={{ flex: 1, minWidth: 0 }}>
          <Typography component="h3" fontSize={16} fontWeight={700}>{title}</Typography>
          {subtitle && <Typography fontSize={14} textColor="text.secondary">{subtitle}</Typography>}
          {children && <Stack direction="row" sx={{ mt: 1, gap: 1, flexWrap: 'wrap', alignItems: 'center' }}>{children}</Stack>}
        </Box>
        <Box sx={{ color: 'text.secondary', lineHeight: 0 }}><TemplateIcon name="chevron" size="small" /></Box>
      </Stack>
    </Card>
  )
}

/** A área de clique do botão cobre a linha inteira; as ações da direita (`position: relative`) ficam por cima dela. */
const openRow = ({ light }: Brand) => ({
  position: 'relative',
  '&:hover': { bgcolor: light },
  '& .row-open': { position: 'static' },
  '& .row-open::after': { content: '""', position: 'absolute', inset: 0 },
} as const)

/** Linha de uma lista: conteúdo à esquerda, ações à direita; quebra no celular. `person` mostra a foto ou as iniciais; `onOpen` torna a linha toda clicável. */
export function Row({ children, person, end, onOpen }: { children: ReactNode; person?: { name: string; photoUrl?: string | null }; end?: ReactNode; onOpen?: () => void }) {
  const brand = useBrand()
  const content = (
    <Stack direction="row" sx={{ gap: 1.25, flexWrap: 'wrap', alignItems: 'center', minWidth: 0 }}>
      {person && <Avatar name={person.name} src={person.photoUrl ?? undefined} size={34} fontSize={13} decorative />}
      {children}
    </Stack>
  )
  return (
    <Stack
      component="li"
      direction="row"
      sx={{ py: 1, mb: '-1px', minHeight: 56, gap: 1.5, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between', borderBottom: '1px solid', borderColor: brand.surface.line, ...(onOpen && openRow(brand)) }}
    >
      {onOpen ? <ButtonBase className="row-open" aria-haspopup="dialog" textAlign="start" focusOffset={-2} onClick={onOpen}>{content}</ButtonBase> : content}
      {end && <Stack direction="row" sx={{ position: 'relative', gap: 1, flexWrap: 'wrap', alignItems: 'center' }}>{end}</Stack>}
    </Stack>
  )
}

/** Lista que usa a largura da tela: uma coluna no celular e mais colunas quando cabem. `min` é a largura mínima de cada uma. */
export function Rows({ children, label, min = 400 }: { children: ReactNode; label: string; min?: number }) {
  return <Box component="ul" aria-label={label} sx={{ listStyle: 'none', m: 0, my: -1, p: 0, overflow: 'hidden', display: 'grid', columnGap: 4, gridTemplateColumns: `repeat(auto-fill, minmax(min(${min}px, 100%), 1fr))` }}>{children}</Box>
}

/** Seções lado a lado quando há largura; uma embaixo da outra quando não há. `equal` deixa todas da mesma altura, ocupando boa parte da tela. */
export function Columns({ children, equal }: { children: ReactNode; equal?: boolean }) {
  return (
    <Box sx={{ display: 'grid', columnGap: 2.5, alignItems: 'start', gridTemplateColumns: 'repeat(auto-fit, minmax(min(440px, 100%), 1fr))', ...(equal && equalSections) }}>
      {children}
    </Box>
  )
}

/** Só na tela larga: no celular as seções ficam empilhadas, e a altura mínima deixaria um vão entre elas. */
const equalSections = { alignItems: { xs: 'start', lg: 'stretch' }, '& > section': { display: 'grid', minHeight: { lg: '55vh' } } } as const

/** Cartões lado a lado que se ajustam à largura da tela. */
export function CardGrid({ children, min = 280 }: { children: ReactNode; min?: number }) {
  return <Box sx={{ display: 'grid', gap: 1.5, gridTemplateColumns: `repeat(auto-fit, minmax(min(${min}px, 100%), 1fr))` }}>{children}</Box>
}

/** Barra de ações da tela, quando elas dependem da situação (jogo, campeonato). */
export function Toolbar({ children }: { children: ReactNode }) {
  return (
    <Box sx={{ mb: 2.5 }}>
      <Card padding={14} borderRadius={16}>
        <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap', alignItems: 'center' }}>{children}</Stack>
      </Card>
    </Box>
  )
}
