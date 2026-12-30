import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Alert, Avatar, Button, Chip, Select, TextField, Typography } from '@tessera-ts/assets'
import { EmptyState } from '@tessera-ts/templates'
import { useState, type ReactNode } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { ClubSummary, Entrant, TournamentDetails } from '../../api/types'
import { ReportImage } from '../../components/ReportImage'
import { SearchPicker } from '../../components/SearchPicker'
import { Columns, Row, Rows, Section } from '../../components/Section'
import { FormDrawer, SideDrawer } from '../../components/SideDrawer'
import { competitorLabel, countOf } from '../../lib/labels'
import { EntrantMark } from './EntrantMark'
import { TeamForm } from './TeamForm'

interface Props { tournament: TournamentDetails }

const playersText = (count: number) => countOf(count, ['jogador', 'jogadores'])

/** Sai do campeonato, recusa ou desfaz. Quem perde o acesso ao privado volta para a lista. */
function useRemoveEntrant(tournament: TournamentDetails) {
  const navigate = useNavigate()
  const { run, pending } = useAction()
  const remove = (entrant: Entrant, message: string) => run(async () => {
    await api.delete(`/api/tournaments/${tournament.id}/entrants/${entrant.id}`)
    if (entrant.isMine && !tournament.isOrganizer && !tournament.settings.isPublic) navigate('/torneios')
  }, message)
  return { remove, pending }
}

/** O que eu posso fazer por mim no campeonato aberto: responder a convites, pedir para entrar ou ver que o pedido foi enviado. */
export function MyEntry({ tournament }: Props) {
  const { run, pending } = useAction()
  const { remove, pending: removing } = useRemoveEntrant(tournament)
  const [form, setForm] = useState<{ team?: Entrant } | null>(null)
  const [choosingClub, setChoosingClub] = useState(false)
  const { kind, isPublic } = tournament.settings
  const url = `/api/tournaments/${tournament.id}`
  const mine = tournament.entrants.filter((e) => e.isMine)
  const isPlaying = tournament.entrants.some((e) => e.players.some((p) => p.person?.id === tournament.myId))
  const canEnter = (isPublic || tournament.isOrganizer) && (kind === 'Clubs' || (mine.length === 0 && !isPlaying))
  const boardClubs = (useGet<ClubSummary[]>('/api/clubs').data ?? []).filter((c) => c.myRole !== null && c.myRole !== 'Member' && !tournament.entrants.some((e) => e.clubId === c.id))
  const busy = pending || removing

  const accept = (entrant: Entrant) => {
    if (kind === 'Teams') setForm({ team: entrant })
    else void run(() => api.post(`${url}/entry`, { clubId: entrant.clubId }), 'Convite aceito.')
  }
  const enter = () => {
    if (kind === 'Teams') setForm({})
    else if (kind === 'Clubs') setChoosingClub(true)
    else void run(() => api.post(`${url}/entry`, {}), tournament.isOrganizer ? 'Você entrou no campeonato.' : 'Pedido enviado para os organizadores.')
  }
  const showEnter = canEnter && (kind !== 'Clubs' || boardClubs.length > 0)
  const waiting = mine.filter((e) => e.status !== 'Accepted')

  return (
    <>
      {(showEnter || waiting.length > 0) && (
        <Stack spacing={1} sx={{ mb: 2.5 }}>
          {waiting.map((entrant) => entrant.status === 'Invited' ? (
            <Alert key={entrant.id} severity="info" title={kind === 'Clubs' ? `${entrant.name} foi convidado` : 'Você foi convidado'}>
              {kind === 'Teams' ? 'Aceite para montar a sua equipe. Você vira o responsável por ela.' : 'Aceite para disputar este campeonato.'}
              <Stack direction="row" sx={{ mt: 1, gap: 1, flexWrap: 'wrap' }}>
                <Button size="small" disabled={busy} onClick={() => accept(entrant)}>{kind === 'Teams' ? 'Aceitar e montar a equipe' : 'Aceitar'}</Button>
                <Button size="small" variant="outlined" disabled={busy} onClick={() => void remove(entrant, 'Convite recusado.')}>Recusar</Button>
              </Stack>
            </Alert>
          ) : (
            <Alert key={entrant.id} severity="info" title={kind === 'Individual' ? 'Pedido enviado' : `Pedido enviado: ${entrant.name}`}>
              Um organizador ainda vai responder.
              <Stack direction="row" sx={{ mt: 1, gap: 1, flexWrap: 'wrap' }}>
                {kind === 'Teams' && <Button size="small" disabled={busy} onClick={() => setForm({ team: entrant })}>Editar equipe</Button>}
                <Button size="small" variant="outlined" disabled={busy} onClick={() => void remove(entrant, 'Pedido cancelado.')}>Cancelar pedido</Button>
              </Stack>
            </Alert>
          ))}
          {showEnter && (
            <Alert severity="info" title={tournament.isOrganizer ? 'Você também vai disputar?' : 'Inscrições abertas'}>
              {tournament.isOrganizer ? 'Quem organiza entra direto, sem pedido.' : 'Um organizador responde ao seu pedido.'}
              <Box sx={{ mt: 1 }}>
                <Button size="small" disabled={busy} onClick={enter}>{{ Teams: 'Inscrever minha equipe', Individual: tournament.isOrganizer ? 'Participar' : 'Pedir para entrar', Clubs: 'Inscrever meu clube' }[kind]}</Button>
              </Box>
            </Alert>
          )}
        </Stack>
      )}
      {form && <TeamForm tournament={tournament} team={form.team} isMine={form.team?.status !== 'Requested'} onClose={() => setForm(null)} />}
      {choosingClub && <ChooseClub tournament={tournament} clubs={boardClubs} onClose={() => setChoosingClub(false)} />}
    </>
  )
}

function ChooseClub({ tournament, clubs, onClose }: Props & { clubs: ClubSummary[]; onClose: () => void }) {
  const { run, pending } = useAction()
  const [clubId, setClubId] = useState<string | null>(clubs[0].id)
  return (
    <FormDrawer title="Inscrever meu clube" submitLabel="Inscrever" pending={pending} disabled={!clubId} onClose={onClose} onSubmit={() => void run(() => api.post(`/api/tournaments/${tournament.id}/entry`, { clubId }), tournament.isOrganizer ? 'Clube inscrito.' : 'Pedido enviado para os organizadores.').then((ok) => ok && onClose())}>
      <Select label="Clube" value={clubId} onChange={setClubId} options={clubs.map((c) => ({ value: c.id, label: c.profile.name }))} />
      <Typography fontSize={14} textColor="text.secondary">Só aparecem os clubes em que você é presidente ou vice.</Typography>
    </FormDrawer>
  )
}

/** Quem disputa, os pedidos e convites, a organização e a descrição. */
export function Participants({ tournament }: Props) {
  const { run, pending } = useAction()
  const { remove, pending: removing } = useRemoveEntrant(tournament)
  const [dialog, setDialog] = useState<'invite' | 'team' | 'name' | null>(null)
  const [openId, setOpenId] = useState<string | null>(null)
  const { club, isOrganizer, settings: { kind, description } } = tournament
  const canChange = tournament.status === 'Registration'
  const byStatus = (status: Entrant['status']) => tournament.entrants.filter((e) => e.status === status)
  const [accepted, requested, invited] = [byStatus('Accepted'), byStatus('Requested'), byStatus('Invited')]
  const busy = pending || removing
  const plural = competitorLabel[kind][1]
  const opened = tournament.entrants.find((e) => e.id === openId)
  const about = (entrant: Entrant) => kind === 'Teams' && entrant.status !== 'Invited' && (
    <Typography fontSize={14} textColor="text.secondary">{[playersText(entrant.players.length), entrant.captain && `Responsável: ${entrant.captain.name}`].filter(Boolean).join(' · ')}</Typography>
  )
  const line = (entrant: Entrant, end?: ReactNode) => (
    <Row
      key={entrant.id}
      end={<>{end}{kind !== 'Teams' && !entrant.isMine && <ReportImage compact personId={entrant.personId} clubId={entrant.clubId} name={entrant.name} imageUrl={entrant.imageUrl} />}</>}
      onOpen={kind === 'Teams' && entrant.status !== 'Invited' ? () => setOpenId(entrant.id) : undefined}
    >
      <EntrantMark entrant={entrant} size={34} />
      <Typography fontWeight={600}>{entrant.name}</Typography>
      {about(entrant)}
    </Row>
  )

  return (
    <>
      {isOrganizer && canChange && requested.length > 0 && (
        <Section title={`Pedidos para entrar (${requested.length})`} icon="mail">
          <Rows label="Pedidos para entrar">
            {requested.map((entrant) => line(entrant, (
              <>
                <Button size="small" disabled={busy} aria-label={`Aceitar ${entrant.name}`} onClick={() => void run(() => api.post(`/api/tournaments/${tournament.id}/entrants/${entrant.id}/accept`), `${entrant.name} está no campeonato.`)}>Aceitar</Button>
                <Button size="small" variant="outlined" disabled={busy} aria-label={`Recusar ${entrant.name}`} onClick={() => void remove(entrant, 'Pedido recusado.')}>Recusar</Button>
              </>
            )))}
          </Rows>
        </Section>
      )}
      <Columns>
        <Section
          title={`${plural[0].toUpperCase()}${plural.slice(1)} (${accepted.length})`} icon={kind === 'Individual' ? 'person' : 'groups'}
          description={club ? 'Só membros do clube. Cada um joga por uma equipe.' : undefined}
          actions={isOrganizer && canChange && (
            <>
              {!club && <Button onClick={() => setDialog('invite')}>Convidar</Button>}
              {kind === 'Teams' && <Button variant={club ? 'contained' : 'outlined'} onClick={() => setDialog('team')}>Criar equipe</Button>}
              {kind === 'Individual' && <Button variant="outlined" onClick={() => setDialog('name')}>Adicionar sem conta</Button>}
            </>
          )}
        >
          {accepted.length === 0 ? <EmptyState icon="person" message={`Sem ${plural} por enquanto`} /> : (
            <Rows label="Participantes">
              {accepted.map((entrant) => line(entrant, kind !== 'Teams' && canChange && (isOrganizer || entrant.isMine) && (
                <Button size="small" variant="text" textColor="error.main" disabled={busy} aria-label={`Retirar ${entrant.name}`} onClick={() => void remove(entrant, `${entrant.name} saiu do campeonato.`)}>Retirar</Button>
              )))}
            </Rows>
          )}
          {isOrganizer && canChange && invited.length > 0 && (
            <Box sx={{ mt: 2.5 }}>
              <Typography component="h3" fontWeight={700}>Convites sem resposta</Typography>
              <Box sx={{ mt: 1 }}>
                <Rows label="Convites sem resposta">
                  {invited.map((entrant) => line(entrant, <Button size="small" variant="text" disabled={busy} aria-label={`Desfazer o convite de ${entrant.name}`} onClick={() => void remove(entrant, 'Convite desfeito.')}>Desfazer</Button>))}
                </Rows>
              </Box>
            </Box>
          )}
        </Section>
        {(!club || description) && (
          <Box>
            {!club && <Organizers tournament={tournament} />}
            {description && (
              <Section title="Sobre o campeonato" icon="info">
                <Box sx={{ whiteSpace: 'pre-line', overflowWrap: 'anywhere' }}><Typography>{description}</Typography></Box>
              </Section>
            )}
          </Box>
        )}
      </Columns>
      {dialog === 'invite' && <InviteDrawer tournament={tournament} onClose={() => setDialog(null)} />}
      {dialog === 'team' && <TeamForm tournament={tournament} onClose={() => setDialog(null)} />}
      {dialog === 'name' && <NameForm tournament={tournament} onClose={() => setDialog(null)} />}
      {opened && <TeamDrawer tournament={tournament} team={opened} onClose={() => setOpenId(null)} />}
    </>
  )
}

/** Jogadores de uma equipe, com o que o responsável, o organizador e o próprio jogador podem fazer. */
function TeamDrawer({ tournament, team, onClose }: Props & { team: Entrant; onClose: () => void }) {
  const { run, pending } = useAction()
  const { remove, pending: removing } = useRemoveEntrant(tournament)
  const [mode, setMode] = useState<'view' | 'edit' | 'remove'>('view')
  const canManage = (tournament.isOrganizer || team.isMine) && tournament.status !== 'Finished'
  const isPlayer = !tournament.club && team.players.some((p) => p.person?.id === tournament.myId)
  if (mode === 'edit') return <TeamForm tournament={tournament} team={team} onClose={() => setMode('view')} />
  if (mode === 'remove') {
    return (
      <FormDrawer title="Retirar equipe" submitLabel="Retirar" danger pending={removing} onClose={() => setMode('view')} onSubmit={() => void remove(team, 'Equipe retirada.').then((ok) => ok && onClose())}>
        <Typography>A equipe "{team.name}" sai do campeonato, com a lista de jogadores.</Typography>
      </FormDrawer>
    )
  }

  return (
    <SideDrawer title={team.name} onClose={onClose} footer={<Button variant="text" onClick={onClose}>Fechar</Button>}>
      {(canManage || isPlayer) && (
        <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>
          {canManage && <Button size="small" variant="outlined" onClick={() => setMode('edit')}>Editar equipe</Button>}
          {canManage && tournament.status === 'Registration' && <Button size="small" variant="text" textColor="error.main" onClick={() => setMode('remove')}>Retirar equipe</Button>}
          {isPlayer && !team.isMine && <Button size="small" variant="text" disabled={pending} onClick={() => void run(() => api.delete(`/api/tournaments/${tournament.id}/players/me`), 'Você saiu da equipe.').then((ok) => ok && onClose())}>Sair da equipe</Button>}
        </Stack>
      )}
      {team.captain && <Typography>Responsável: {team.captain.name}</Typography>}
      <Typography component="h3" fontWeight={700}>{playersText(team.players.length)}</Typography>
      {team.players.length > 0 && (
        <Rows label="Jogadores">
          {team.players.map((player) => (
            <Row key={player.id} person={{ name: player.name, photoUrl: player.person?.photoUrl }} end={<ReportImage compact personId={player.person?.id} name={player.name} imageUrl={player.person?.photoUrl} />}><Typography fontWeight={600}>{player.name}</Typography></Row>
          ))}
        </Rows>
      )}
    </SideDrawer>
  )
}

function InviteDrawer({ tournament, onClose }: Props & { onClose: () => void }) {
  const { run, pending } = useAction()
  const { kind } = tournament.settings
  const isClubs = kind === 'Clubs'
  const excluded = tournament.entrants.filter((e) => e.status !== 'Requested').flatMap((e) => e.clubId ?? e.personId ?? [])
  return (
    <SideDrawer title={isClubs ? 'Convidar clube' : 'Convidar'} onClose={onClose} footer={<Button onClick={onClose}>Concluir</Button>}>
      <Typography textColor="text.secondary">
        {{ Teams: 'Convide quem vai ser o responsável por uma equipe. A pessoa monta o time ao aceitar.', Individual: 'A pessoa recebe o convite no Início e decide se entra.', Clubs: 'A diretoria do clube recebe o convite no Início.' }[kind]}
      </Typography>
      <SearchPicker
        source={isClubs ? 'clubs' : 'people'} label={isClubs ? 'Procurar clube' : 'Procurar pessoa'} action="Convidar" excluded={excluded} disabled={pending}
        onPick={({ id, name }) => void run(() => api.post(`/api/tournaments/${tournament.id}/invitations`, isClubs ? { clubId: id } : { personId: id }), `Convite enviado para ${name}.`)}
      />
    </SideDrawer>
  )
}

function NameForm({ tournament, onClose }: Props & { onClose: () => void }) {
  const { run, pending } = useAction()
  const [name, setName] = useState('')
  return (
    <FormDrawer title="Adicionar sem conta" submitLabel="Adicionar" pending={pending} disabled={!name.trim()} onClose={onClose} onSubmit={() => void run(() => api.post(`/api/tournaments/${tournament.id}/entrants`, { name: name.trim() }), 'Competidor adicionado.').then((ok) => ok && onClose())}>
      <TextField label="Nome do competidor" required autoFocus value={name} onChange={setName} maxLength={40} helperText="Para quem não usa o sistema. Quem tem conta deve ser convidado." />
    </FormDrawer>
  )
}

function Organizers({ tournament }: Props) {
  const { run, pending } = useAction()
  const [adding, setAdding] = useState(false)
  const url = `/api/tournaments/${tournament.id}/organizers`
  return (
    <Section title="Organizadores" icon="settings" description="Cuidam das inscrições, dos jogos e dos placares." actions={tournament.isOrganizer && <Button variant="outlined" onClick={() => setAdding(true)}>Adicionar</Button>}>
      <Rows label="Organizadores">
        {tournament.organizers.map((person) => (
          <Row key={person.id} end={tournament.isOrganizer && person.id !== tournament.creatorId && (
            <Button size="small" variant="text" textColor="error.main" disabled={pending} aria-label={`Tirar ${person.name} da organização`} onClick={() => void run(() => api.delete(`${url}/${person.id}`), `${person.name} saiu da organização.`)}>Tirar</Button>
          )}>
            <Avatar name={person.name} src={person.photoUrl ?? undefined} size={34} fontSize={13} decorative />
            <Typography fontWeight={600}>{person.name}</Typography>
            {person.id === tournament.creatorId && <Chip label="Criou o campeonato" color="success" />}
          </Row>
        ))}
      </Rows>
      {adding && (
        <SideDrawer title="Adicionar organizador" onClose={() => setAdding(false)} footer={<Button onClick={() => setAdding(false)}>Concluir</Button>}>
          <Typography textColor="text.secondary">Pode ser mais de um. Eles fazem tudo, menos excluir o campeonato.</Typography>
          <SearchPicker
            source="people" label="Procurar pessoa" action="Adicionar" excluded={tournament.organizers.map((p) => p.id)} disabled={pending}
            onPick={({ id, name }) => void run(() => api.put(`${url}/${id}`, {}), `${name} agora organiza o campeonato.`)}
          />
        </SideDrawer>
      )}
    </Section>
  )
}
