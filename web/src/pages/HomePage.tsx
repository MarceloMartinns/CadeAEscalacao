import Stack from '@mui/material/Stack'
import { Alert, Button, Card, Chip, Typography } from '@tessera-ts/assets'
import { DateBadge, EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useNavigate } from 'react-router'
import { api, useAction, useGet } from '../api/client'
import type { Home, HomeAlert, HomeGame, Me } from '../api/types'
import { Async } from '../components/Async'
import { AttendanceButtons } from '../components/AttendanceButtons'
import { Page } from '../components/Page'
import { CardGrid, Columns, LinkCard, Section } from '../components/Section'
import { formatDateTime, formatLongDate, formatPercent, parseDate, toIsoDate } from '../lib/format'
import { friendlyStatusLabel, gameStatusLabel, modalityLabel, spotsText } from '../lib/labels'

const actionText: Record<HomeGame['action'], string | null> = {
  None: null,
  AssignSides: 'É a sua vez de escalar.',
  ChooseSide: 'Escolha em qual time você joga.',
}

/** Tela em que a diretoria responde à pendência. */
const alertTarget = ({ kind, clubId, tournamentId }: HomeAlert) =>
  tournamentId ? `/torneios/${tournamentId}` : `/clubes/${clubId}?aba=${kind === 'FriendlyInvitation' ? 'amistosos' : 'membros'}`

/** "Dom" e "20/12", para a caixinha de data do jogo. */
function shortDate(iso: string) {
  const date = parseDate(iso)
  const weekday = date.toLocaleDateString('pt-BR', { weekday: 'short' }).replace('.', '')
  return { weekday: weekday.charAt(0).toUpperCase() + weekday.slice(1), day: date.toLocaleDateString('pt-BR', { day: '2-digit', month: '2-digit' }) }
}

export function HomePage() {
  const navigate = useNavigate()
  const { run, pending } = useAction()
  const home = useGet<Home>('/api/home')
  const profile = useGet<Me>('/api/me').data?.profile
  const name = profile?.nickname ?? profile?.firstName
  return (
    <Page title={name ? `Olá, ${name}` : 'Início'} subtitle={formatLongDate(toIsoDate(new Date()))}>
      <Async query={home}>
        {({ games, friendlies, championships, alerts }) => {
          const unanswered = friendlies.filter((f) => f.isGoing === null)
          return (
          <>
            {alerts.length + unanswered.length > 0 && (
              <Stack spacing={1} sx={{ mb: 2.5 }}>
                {alerts.map((alert, index) => alert.kind === 'ClubInvitation' ? (
                  <Alert key={index} severity="info" title={alert.clubName}>
                    {alert.text}
                    <Stack direction="row" sx={{ mt: 1, gap: 1, flexWrap: 'wrap' }}>
                      <Button size="small" disabled={pending} aria-label={`Aceitar o convite do ${alert.clubName}`} onClick={() => void run(() => api.post(`/api/clubs/${alert.clubId}/invitations/answer`, { accept: true }), `Você agora é do ${alert.clubName}.`)}>Aceitar</Button>
                      <Button size="small" variant="outlined" disabled={pending} aria-label={`Recusar o convite do ${alert.clubName}`} onClick={() => void run(() => api.post(`/api/clubs/${alert.clubId}/invitations/answer`, { accept: false }), 'Convite recusado.')}>Recusar</Button>
                    </Stack>
                  </Alert>
                ) : (
                  <Alert key={index} severity="info" title={alert.clubName} action={<Button size="small" variant="text" onClick={() => navigate(alertTarget(alert))}>Responder</Button>}>
                    {alert.text}
                  </Alert>
                ))}
                {unanswered.map((f) => (
                  <Alert key={`${f.id}-${f.clubId}`} severity="info" title={`Amistoso do ${f.clubName} contra ${f.opponentName}`}>
                    {[formatDateTime(f.playsAt), modalityLabel[f.modality], f.location, spotsText(f.goingCount, f.maxPlayers)].filter(Boolean).join(' · ')}
                    <Stack direction="row" sx={{ mt: 1, gap: 1, flexWrap: 'wrap' }}>
                      <AttendanceButtons clubId={f.clubId} friendlyId={f.id} opponentName={f.opponentName} isGoing={null} />
                    </Stack>
                  </Alert>
                ))}
              </Stack>
            )}
            {championships.length === 0 && games.length === 0 && friendlies.length === 0 ? (
              <Card padding={24} borderRadius={16}>
                <EmptyState
                  icon="person"
                  message="Você ainda não está em nenhum campeonato."
                  description="Procure o clube em que você joga ou crie o seu."
                  action={<Button onClick={() => navigate('/clubes')}>Ver clubes</Button>}
                />
              </Card>
            ) : (
              <Columns>
                <Section title="Próximos jogos" icon="calendar">
                  {games.length + friendlies.length === 0 ? (
                    <EmptyState icon={<TemplateIcon name="calendar" size="inherit" />} message="Nenhum jogo marcado" description="A lista aparece aqui quando a diretoria abrir." />
                  ) : (
                    <CardGrid>
                      {games.map((game) => (
                        <LinkCard
                          key={game.id} href={`/jogos/${game.id}`} title={game.championshipName} subtitle={game.clubName}
                          start={<DateBadge day={shortDate(game.date).weekday} time={shortDate(game.date).day} />}
                        >
                          <Chip label={gameStatusLabel[game.status]} color="info" />
                          <Chip label={game.isOnTheList ? 'Seu nome está na lista' : 'Você está fora da lista'} color={game.isOnTheList ? 'success' : 'neutral'} />
                          {actionText[game.action] && <Typography fontSize={14} fontWeight={700} textColor="secondary.main">{actionText[game.action]}</Typography>}
                        </LinkCard>
                      ))}
                      {friendlies.map((f) => (
                        <LinkCard
                          key={`${f.id}-${f.clubId}`} href={`/clubes/${f.clubId}?aba=amistosos`} title={`Amistoso contra ${f.opponentName}`}
                          subtitle={[f.clubName, modalityLabel[f.modality], formatDateTime(f.playsAt).slice(-5)].join(' · ')}
                          start={<DateBadge day={shortDate(toIsoDate(new Date(f.playsAt))).weekday} time={shortDate(toIsoDate(new Date(f.playsAt))).day} />}
                        >
                          {f.status === 'Proposed' && <Chip label={friendlyStatusLabel.Proposed} color="info" />}
                          <Chip label={f.isWaiting ? 'Você está na suplência' : f.isGoing ? 'Seu nome está na lista' : f.isGoing === null ? 'Falta responder' : 'Você não vai'} color={f.isWaiting ? 'info' : f.isGoing ? 'success' : 'neutral'} />
                        </LinkCard>
                      ))}
                    </CardGrid>
                  )}
                </Section>
                {championships.length > 0 && <Section title="Minha posição" icon="trophy">
                  <CardGrid>
                    {championships.map((item) => (
                      <LinkCard
                        key={item.id} href={`/campeonatos/${item.id}`} title={item.name} subtitle={[item.clubName, item.seasonName].filter(Boolean).join(' · ')} icon="trophy"
                        start={item.place === null ? undefined : <Typography component="span" fontSize={32} fontWeight={700} textColor="primary.main">{item.place}º</Typography>}
                      >
                        <Typography fontSize={14} fontWeight={600}>
                          {item.place === null ? 'Você ainda não jogou nesta temporada.' : `${item.points} pontos em ${item.games} ${item.games === 1 ? 'jogo' : 'jogos'} (${formatPercent(item.performance)})`}
                        </Typography>
                      </LinkCard>
                    ))}
                  </CardGrid>
                </Section>}
              </Columns>
            )}
          </>
          )
        }}
      </Async>
    </Page>
  )
}
