import Stack from '@mui/material/Stack'
import useMediaQuery from '@mui/material/useMediaQuery'
import { Button, Chip, IconButton, Link, Select, Typography } from '@tessera-ts/assets'
import { DataTable, EmptyState, TemplateIcon, type DataTableColumn } from '@tessera-ts/templates'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { CreatedId, GameDaySummary } from '../../api/types'
import { Async } from '../../components/Async'
import { FormDrawer } from '../../components/SideDrawer'
import { seasonIdOn } from '../../components/PlayerProfile'
import { Section } from '../../components/Section'
import { formatDate, formatLongDate, formatResult, toIsoDate } from '../../lib/format'
import { gameStatusLabel } from '../../lib/labels'
import { teamsOf } from '../../lib/teams'
import type { ChampionshipTabProps } from './ChampionshipPage'
import { GameDateDrawer, GameDateField, isInSeason } from './GameDate'
import { GameVotingDrawer } from './GameVotingDrawer'
import { useSeasonFilter } from './useSeasonFilter'

const WEEK = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']

/** Próxima data (a partir de hoje) que cai no dia do campeonato. */
function nextMatchDate(matchDay: string) {
  const date = new Date()
  date.setHours(0, 0, 0, 0)
  date.setDate(date.getDate() + ((WEEK.indexOf(matchDay) - date.getDay() + 7) % 7))
  return date
}

export function GamesTab({ championship }: ChampionshipTabProps) {
  const navigate = useNavigate()
  const games = useGet<GameDaySummary[]>(`/api/championships/${championship.id}/game-days`)
  const { run, pending } = useAction()
  const { includes, filter } = useSeasonFilter(championship)
  const teams = teamsOf(championship.settings)
  const [opening, setOpening] = useState(false)
  const [voting, setVoting] = useState<GameDaySummary | null>(null)
  const [deleting, setDeleting] = useState<GameDaySummary | null>(null)
  const [moving, setMoving] = useState<GameDaySummary | null>(null)
  const [date, setDate] = useState<Date | null>(() => nextMatchDate(championship.settings.matchDay))
  const [absent, setAbsent] = useState<string[]>([])
  const [chosenCoach, setChosenCoach] = useState<string | null>(null)
  // No celular, professor e situação vão para as outras colunas: o botão precisa aparecer sem rolar para o lado.
  const isNarrow = useMediaQuery('(max-width: 599px)')
  const regulars = championship.players.filter((p) => p.kind === 'Regular')

  // O rodízio sugere o professor; quem avisou que não vai sai das opções.
  const available = regulars.filter(({ person }) => !absent.includes(person.id))
  const coachId = available.some(({ person }) => person.id === chosenCoach) ? chosenCoach : championship.rotation.find((id) => !absent.includes(id)) ?? null
  const partner = available.find(({ person }) => person.id === championship.players.find((p) => p.person.id === coachId)?.partnerId)

  const status = (game: GameDaySummary) => <Chip label={gameStatusLabel[game.status]} color={game.status === 'Finished' || game.status === 'Cancelled' ? 'neutral' : 'success'} />
  // Larguras em porcentagem: a sobra da tela larga se divide entre as colunas, sem grudar o placar no professor.
  const wideColumns: DataTableColumn<GameDaySummary>[] = [
    { id: 'coach', header: 'Professor', width: '21%', minWidth: 130, value: (game) => game.coachName ?? '', render: (game) => game.coachName ?? '–' },
    { id: 'status', header: 'Situação', width: '14%', minWidth: 130, searchable: false, value: (game) => gameStatusLabel[game.status], render: status },
  ]
  // A diretoria muda a data; só o presidente exclui.
  const manageButtons = (game: GameDaySummary) => (
    <Stack direction="row" sx={{ gap: 0.5, justifyContent: 'flex-end' }}>
      {game.status !== 'Cancelled' && <IconButton size="small" iconColor="primary.main" icon={<TemplateIcon name="edit" size="inherit" />} label={`Alterar a data do jogo de ${formatLongDate(game.date)}`} onClick={() => setMoving(game)} />}
      {championship.isPresident && <IconButton size="small" iconColor="error.main" icon={<TemplateIcon name="delete" size="inherit" />} label={`Excluir o jogo de ${formatLongDate(game.date)}`} onClick={() => setDeleting(game)} />}
    </Stack>
  )
  const manageColumn: DataTableColumn<GameDaySummary> = { id: 'manage', header: 'Ações', align: 'right', width: 100, searchable: false, sortable: false, render: manageButtons }

  return (
    <Section title="Jogos" icon="calendar" actions={(
      <>
        {filter}
        {championship.isBoard && <Button disabled={regulars.length === 0} onClick={() => setOpening(true)}>Abrir lista de jogo</Button>}
      </>
    )}>
      <Async query={games}>
        {(all) => {
          const list = all.filter((game) => includes(game.date))
          if (list.length === 0 && all.length > 0) return <EmptyState icon={<TemplateIcon name="calendar" size="inherit" />} message="Nenhum jogo nesta temporada" description="Escolha outra temporada ou “Todos os jogos”." />
          return list.length === 0 ? <EmptyState icon={<TemplateIcon name="calendar" size="inherit" />} message="Nenhum jogo ainda" description={championship.isBoard && regulars.length === 0 ? 'Defina os mensalistas na aba Membros do clube antes de abrir a primeira lista.' : undefined} /> : (
          <DataTable
            rows={list}
            getRowId={(game) => game.id}
            aria-label="Jogos"
            search={!isNarrow && list.length > 8 ? { label: 'Buscar professor' } : false}
            icon={false}
            pagination={false}
            columns={[
              {
                id: 'date', header: 'Data', rowHeader: true, width: isNarrow ? undefined : '22%', minWidth: isNarrow ? 90 : 190, value: (game) => game.date, searchable: false,
                render: (game) => (
                  <>
                    <Link href={`/jogos/${game.id}`} fontWeight={600}>{isNarrow ? formatDate(game.date) : formatLongDate(game.date)}</Link>
                    {isNarrow && game.coachName && <Typography fontSize={13} textColor="text.secondary">{game.coachName}</Typography>}
                  </>
                ),
              },
              { id: 'score', header: 'Placar', align: 'center', width: isNarrow ? 64 : '20%', minWidth: isNarrow ? undefined : 150, searchable: false, sortable: false, render: (game) => <Typography component="span" fontSize={14} fontWeight={700}>{formatResult(game, teams) ?? '–'}</Typography> },
              ...(isNarrow ? [] : wideColumns),
              {
                id: 'players', header: isNarrow ? 'Votação' : 'Jogadores e votação', align: 'right', width: isNarrow ? 80 : 180, searchable: false, sortable: false,
                render: (game) => {
                  const content = game.status === 'Finished'
                    ? <Button size="small" variant="outlined" aria-label={`Ver jogadores e votação, ${formatLongDate(game.date)}`} onClick={() => setVoting(game)}>{isNarrow ? 'Ver' : 'Ver jogadores'}</Button>
                    : isNarrow ? status(game) : '–'
                  // No celular as ações ficam embaixo, porque outra coluna só apareceria rolando para o lado.
                  return isNarrow && championship.isBoard ? <Stack sx={{ alignItems: 'flex-end', gap: 0.5 }}>{content}{manageButtons(game)}</Stack> : content
                },
              },
              ...(championship.isBoard && !isNarrow ? [manageColumn] : []),
            ]}
          />
          )
        }}
      </Async>
      {voting && <GameVotingDrawer game={voting} teams={teams} scope={{ clubId: championship.clubId, championshipId: championship.id, seasonId: seasonIdOn(voting.date, championship) }} onClose={() => setVoting(null)} />}
      {moving && <GameDateDrawer game={moving} seasons={championship.seasons} onClose={() => setMoving(null)} />}
      {deleting && (
        <FormDrawer
          danger title="Excluir o jogo" submitLabel="Excluir jogo" pending={pending} onClose={() => setDeleting(null)}
          onSubmit={() => void run(() => api.delete(`/api/game-days/${deleting.id}`), 'Jogo excluído.').then((ok) => ok && setDeleting(null))}
        >
          <Typography><strong>{formatLongDate(deleting.date)}</strong>{formatResult(deleting, teams) && `, ${formatResult(deleting, teams)}`}</Typography>
          <Typography>
            {deleting.status === 'Finished'
              ? 'A lista, os times, o placar e os votos somem de vez. A classificação é recalculada sem este jogo.'
              : 'A lista e os times somem de vez.'} Não dá para desfazer.
          </Typography>
        </FormDrawer>
      )}
      {opening && (
        <FormDrawer
          title="Abrir lista de jogo" submitLabel="Abrir lista" pending={pending} disabled={!coachId || !isInSeason(date, championship.seasons)} onClose={() => setOpening(false)}
          onSubmit={() => void run(async () => {
            const { id } = await api.post<CreatedId>(`/api/championships/${championship.id}/game-days`, { date: toIsoDate(date!), coachPersonId: coachId, absentPersonIds: absent })
            navigate(`/jogos/${id}`)
          }, 'Lista aberta.')}
        >
          <Typography fontSize={14} textColor="text.secondary">Todos os mensalistas entram na lista. Quem não vai tira o próprio nome.</Typography>
          <GameDateField value={date} onChange={setDate} seasons={championship.seasons} />
          <Select label="Mensalistas que já avisaram que não vão" multiple searchable value={absent} onChange={setAbsent} options={regulars.map(({ person }) => ({ value: person.id, label: person.name }))} />
          <Select label="Professor" required searchable value={coachId} onChange={setChosenCoach} options={available.map(({ person }) => ({ value: person.id, label: person.name }))} helperText={coachId ? partner ? `Dupla: ${partner.person.name}. Dá para trocar depois de abrir a lista.` : 'Sem dupla disponível. Indique uma depois de abrir a lista.' : undefined} />
        </FormDrawer>
      )}
    </Section>
  )
}
