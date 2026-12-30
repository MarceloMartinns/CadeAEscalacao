import { Skeleton } from '@tessera-ts/assets'
import type { MouseEvent } from 'react'
import { Navigate, Outlet, Route, Routes, useNavigate } from 'react-router'
import { useGet } from './api/client'
import type { Me } from './api/types'
import { AuthPage } from './pages/auth/AuthPage'
import { ForgotPassword, ResetPassword, SignIn, SignUp } from './pages/auth/forms'
import { ChampionshipPage } from './pages/championship/ChampionshipPage'
import { GameDayPage } from './pages/championship/GameDayPage'
import { ClubPage } from './pages/club/ClubPage'
import { ClubsPage } from './pages/club/ClubsPage'
import { GuidePage } from './pages/help/GuidePage'
import { HomePage } from './pages/HomePage'
import { NotFoundPage } from './pages/NotFoundPage'
import { DeleteAccountButton } from './pages/privacy/MyData'
import { PRIVACY, PrivacyPage } from './pages/privacy/PrivacyPage'
import { ProfileForm, ProfilePage } from './pages/ProfilePage'
import { ReportsPage } from './pages/ReportsPage'
import { TournamentPage } from './pages/tournament/TournamentPage'
import { TournamentsPage } from './pages/tournament/TournamentsPage'

export function App() {
  const navigate = useNavigate()

  /** Os links do Tessera são `<a href>`; os internos trocam de tela sem recarregar o site. */
  function followLink(event: MouseEvent) {
    const link = (event.target as Element).closest('a')
    const opensElsewhere = event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || link?.target === '_blank'
    if (!link || opensElsewhere || event.defaultPrevented || link.origin !== location.origin || link.pathname.startsWith('/api/')) return
    event.preventDefault()
    navigate(link.pathname + link.search + link.hash)
  }

  return (
    <div onClick={followLink}>
      <Routes>
        <Route element={<AuthPage />}>
          <Route path="/entrar" element={<SignIn />} />
          <Route path="/cadastro" element={<SignUp />} />
          <Route path="/esqueci-senha" element={<ForgotPassword />} />
          <Route path="/redefinir-senha" element={<ResetPassword />} />
        </Route>
        <Route path={PRIVACY} element={<AuthPage wide><PrivacyPage /></AuthPage>} />
        <Route element={<RequireProfile />}>
          <Route index element={<HomePage />} />
          <Route path="/como-usar" element={<GuidePage />} />
          <Route path="/perfil" element={<ProfilePage />} />
          <Route path="/denuncias" element={<ReportsPage />} />
          <Route path="/clubes" element={<ClubsPage />} />
          <Route path="/clubes/:id" element={<ClubPage />} />
          <Route path="/campeonatos/:id" element={<ChampionshipPage />} />
          <Route path="/jogos/:id" element={<GameDayPage />} />
          <Route path="/torneios" element={<TournamentsPage />} />
          <Route path="/torneios/:id" element={<TournamentPage />} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Routes>
    </div>
  )
}

/** Sem login, vai para a entrada. Com login e sem cadastro completo, pede os dados antes de tudo. */
function RequireProfile() {
  const me = useGet<Me>('/api/me')
  if (me.error && !me.data) return <Navigate to="/entrar" replace />
  if (!me.data) return <Skeleton variant="rectangular" height="100vh" />
  return me.data.profile ? <Outlet /> : <AuthPage wide><ProfileForm me={me.data} /><DeleteAccountButton /></AuthPage>
}
