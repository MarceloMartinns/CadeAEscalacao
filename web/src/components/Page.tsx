import { useQueryClient } from '@tanstack/react-query'
import { Avatar, ButtonBase, Card, IconButton, Link, Tabs, Typography, type BreadcrumbItem, type ListItemData } from '@tessera-ts/assets'
import { DashboardShell, TemplateIcon, type TemplateIconName } from '@tessera-ts/templates'
import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { useTheme } from '@mui/material/styles'
import useMediaQuery from '@mui/material/useMediaQuery'
import { useContext, useEffect, useLayoutEffect, type ReactNode } from 'react'
import { useLocation, useNavigate, useSearchParams } from 'react-router'
import { api, useAction, useGet } from '../api/client'
import type { ClubSummary, Me } from '../api/types'
import { disablePush } from '../lib/push'
import { BrandContext } from '../theme/brand'
import { ClubAvatar } from './ClubAvatar'
import { PageHero } from './PageHero'

/** `clubId` marca o clube no menu e pinta a tela com as cores dele. Nulo: a tela não é de clube nenhum; sem valor: ainda não se sabe. */
interface PageProps {
  title: string
  subtitle?: ReactNode
  /** Desenho antes do título: um ícone ou o avatar do clube. */
  icon?: TemplateIconName | 'club'
  /** Escudo, com `icon="club"`. Sem ele, aparecem as iniciais. */
  crestUrl?: string | null
  /** Etiquetas ao lado do título (situação do jogo, cargo no clube). */
  badges?: ReactNode
  /** Ação principal da tela. */
  actions?: ReactNode
  /** Botão pequeno no canto de cima do topo. */
  corner?: ReactNode
  clubId?: string | null
  breadcrumbs?: BreadcrumbItem[]
  children: ReactNode
}

const BRAND = 'Cadê a escalação?'
const GUIDE = '/como-usar'
const CLUB_SCREENS = /^\/(clubes\/.|campeonatos\/|jogos\/|torneios\/)/
const icon = (name: TemplateIconName) => <TemplateIcon name={name} size="small" />

/** Casca das telas internas: menu lateral com os clubes da pessoa, topo com o gramado e conteúdo. */
export function Page({ title, clubId, children, ...hero }: PageProps) {
  const { pathname } = useLocation()
  const navigate = useNavigate()
  const client = useQueryClient()
  const { run } = useAction()
  const isWide = useMediaQuery(useTheme().breakpoints.up('lg'), { noSsr: true })
  const me = useGet<Me>('/api/me').data
  const clubs = useGet<ClubSummary[]>('/api/clubs').data
  const { brand: { surface, soft }, setColors } = useContext(BrandContext)
  const isGuide = pathname === GUIDE
  const userName = me?.profile?.nickname ?? me?.profile?.firstName ?? 'Conta'

  useEffect(() => {
    document.title = `${title} · ${BRAND}`
  }, [title])

  // Antes de pintar a tela, para ela não aparecer com as cores erradas. Enquanto não se sabe o clube, as cores ficam como estão.
  const isLoading = CLUB_SCREENS.test(pathname) && (clubId === undefined || (clubId !== null && !clubs))
  const colors = clubs?.find((club) => club.id === clubId)?.profile.colors ?? null
  useLayoutEffect(() => {
    if (!isLoading) setColors(colors)
  }, [isLoading, colors, setColors])

  async function signOut() {
    // Quem sai deixa de receber os avisos neste aparelho, que pode ser de outra pessoa.
    if (await run(async () => { await disablePush().catch(() => undefined); await api.post('/api/auth/logout') })) {
      client.clear()
      navigate('/entrar')
    }
  }

  const items: ListItemData[] = [
    { id: '/', primary: 'Início', icon: icon('home'), href: '/' },
    { id: '/clubes', primary: 'Clubes', icon: icon('search'), href: '/clubes' },
    { id: '/torneios', primary: 'Campeonatos', icon: icon('trophy'), href: '/torneios' },
    { id: '/perfil', primary: 'Meu cadastro', icon: icon('person'), href: '/perfil' },
    ...(clubs ?? []).map((club) => ({
      id: `/clubes/${club.id}`,
      primary: club.profile.nickname,
      icon: <ClubAvatar club={club} size={28} />,
      href: `/clubes/${club.id}`,
      group: 'Meus clubes',
    })),
  ]

  return (
    <DashboardShell
      brand={(
        <Stack direction="row" spacing={1} sx={{ alignItems: 'center', whiteSpace: 'nowrap' }}>
          <Box component="img" src="/favicon.svg" alt="" sx={{ width: 30, height: 30 }} />
          <Typography fontSize={16} fontWeight={700} textColor="primary.main">{BRAND}</Typography>
        </Stack>
      )}
      sideMenuBackgroundColor="#FFFFFF"
      sideMenu={{ items, selectedId: clubId ? `/clubes/${clubId}` : pathname.startsWith('/torneios/') ? '/torneios' : pathname }}
      sideMenuFooter={(
        <Stack spacing={1}>
          <ButtonBase
            href={GUIDE} fullWidth justifyContent="flex-start" gap={12} padding="10px 12px" borderRadius={8} aria-current={isGuide ? 'page' : undefined}
            backgroundColor={isGuide ? 'primary.main' : undefined} textColor={isGuide ? '#FFFFFF' : 'text.primary'} hover={{ backgroundColor: isGuide ? 'primary.main' : soft }}
          >
            {icon('info')}
            Como usar
          </ButtonBase>
          <Stack direction="row" spacing={1.25} sx={{ alignItems: 'center', p: 1.25, borderRadius: 3, bgcolor: surface.soft, border: `1px solid ${surface.line}` }}>
            <Avatar name={userName} src={me?.photoUrl ?? undefined} size={36} decorative />
            <Box sx={{ flex: 1, minWidth: 0, '& a': { display: 'block', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' } }}>
              <Link href="/perfil" underline="hover" fontWeight={600} textColor="text.primary">{userName}</Link>
            </Box>
            <IconButton icon={<TemplateIcon name="login" size="inherit" />} label="Sair" size="small" onClick={() => void signOut()} />
          </Stack>
        </Stack>
      )}
      // Na tela larga o menu está sempre aberto; na estreita, este topo tem o botão dele.
      header={isWide ? false : { title: BRAND, titleComponent: 'h2', titleColor: 'primary.main', titleFontSize: 18, padding: '12px 0' }}
      footer={false}
      backgroundColor={surface.page}
      contentMaxWidth={1800}
      contentPadding={isWide ? 24 : '0 16px 24px'}
    >
      <PageHero title={title} {...hero} />
      {children}
    </DashboardShell>
  )
}

/** Abas guardadas no endereço (`?aba=`), para o botão voltar e os links funcionarem. O resto do endereço, como a temporada, continua. */
export function PageTabs({ label, tabs }: { label: string; tabs: { value: string; label: string; content: ReactNode }[] }) {
  const [params, setParams] = useSearchParams()
  const current = tabs.find((tab) => tab.value === params.get('aba')) ?? tabs[0]
  const open = (value: string) => setParams((previous) => {
    const next = new URLSearchParams(previous)
    next.set('aba', value)
    return next
  }, { replace: true })
  return (
    <>
      <Card padding={6} borderRadius={16}>
        <Tabs
          aria-label={label}
          items={tabs.map((tab) => ({ value: tab.value, label: tab.label, panelId: 'painel' }))}
          value={current.value}
          onChange={open}
        />
      </Card>
      <Box id="painel" role="tabpanel" sx={{ pt: 2.5 }}>{current.content}</Box>
    </>
  )
}
