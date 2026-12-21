import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { useTheme } from '@mui/material/styles'
import useMediaQuery from '@mui/material/useMediaQuery'
import { Avatar, Button, ButtonBase, Card, Rating, Select, Typography } from '@tessera-ts/assets'
import { DataTable, EmptyState, type DataTableColumn } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { ClubDetails, PersonSkills, PlayerKind, Position, RosterPlayer } from '../../api/types'
import { Async } from '../../components/Async'
import { GuestField } from '../../components/GuestField'
import { FormDrawer, SideDrawer } from '../../components/SideDrawer'
import { Section } from '../../components/Section'
import { PlayerProfile } from '../../components/PlayerProfile'
import { formatOverall, overallOf } from '../../components/SkillProfile'
import { SkillVoteDrawer } from '../../components/SkillVoteDrawer'
import { kindLabel, optionsOf, positionLabel } from '../../lib/labels'
import { useBrand } from '../../theme/brand'
import type { ChampionshipTabProps } from './ChampionshipPage'

/**
 * No Tessera, o `align` da coluna empata com o alinhamento padrão da tabela e perde quando outra tabela já foi
 * aberta antes. Aqui ele é repetido com mais prioridade: "Média" no centro e "Avaliação" à direita.
 */
const alignSx = (isNarrow: boolean) => ({
  minWidth: 0,
  '& tr > :last-child:not([colspan])': { textAlign: 'right' },
  ...(!isNarrow && { '& tr > :nth-last-of-type(2)': { textAlign: 'center' } }),
})

type Draft = Pick<RosterPlayer, 'person' | 'kind' | 'positions' | 'rating'>

export function RosterTab({ championship }: ChampionshipTabProps) {
  const { soft } = useBrand()
  const { run, pending } = useAction()
  const club = useGet<ClubDetails>(`/api/clubs/${championship.clubId}`)
  const votes = useGet<PersonSkills[]>(`/api/clubs/${championship.clubId}/votes`)
  // A ficha fica ao lado da tabela quando cabe; senão, abre por cima.
  const isWide = useMediaQuery(useTheme().breakpoints.up('lg'), { noSsr: true })
  const isNarrow = useMediaQuery('(max-width: 599px)', { noSsr: true })
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [voting, setVoting] = useState<PersonSkills | null>(null)
  const [adding, setAdding] = useState(false)
  const [people, setPeople] = useState<string[]>([])
  // Quem foi criado aqui já entrou no elenco ao entrar no clube; só falta o tipo escolhido.
  const [created, setCreated] = useState<string[]>([])
  const [kind, setKind] = useState<PlayerKind>('Regular')
  const [draft, setDraft] = useState<Draft | null>(null)
  const [removing, setRemoving] = useState<RosterPlayer | null>(null)
  const url = `/api/championships/${championship.id}/players`
  const available = [
    ...(club.data?.members.filter(({ person }) => !championship.roster.some((p) => p.person.id === person.id)) ?? []),
    ...championship.roster.filter(({ person }) => created.includes(person.id)),
  ]

  const ratingsOf = (player: RosterPlayer) => votes.data?.find((v) => v.person.id === player.person.id)
  const selected = championship.roster.find((p) => p.person.id === selectedId) ?? (isWide ? championship.roster[0] : undefined)

  const profile = (player: RosterPlayer) => (
    <PlayerProfile clubId={championship.clubId} championshipId={championship.id} person={player.person}>
      {championship.isBoard && (
        <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'flex-end' }}>
          {player.rating !== null && <Box sx={{ mr: 'auto' }}><Typography fontSize={12} textColor="text.secondary">Nota da diretoria</Typography><Rating label="Nota da diretoria" hideLabel readOnly size="small" value={player.rating} /></Box>}
          <Button size="small" variant="text" textColor="error.main" disabled={pending} aria-label={`Tirar ${player.person.name} do elenco`} onClick={() => setRemoving(player)}>Tirar</Button>
          <Button size="small" variant="outlined" aria-label={`Editar ${player.person.name}`} onClick={() => setDraft(player)}>Editar</Button>
        </Stack>
      )}
    </PlayerProfile>
  )

  return (
    <>
      <Section
        title={`Elenco (${championship.roster.length})`} icon="groups" description="Clique em um jogador para ver a ficha. A média é a dos votos dos companheiros nas habilidades."
        actions={championship.isBoard && <Button onClick={() => { setPeople([]); setCreated([]); setAdding(true) }}>Colocar no elenco</Button>}
      >
        {championship.roster.length === 0 ? <EmptyState icon="person" message="O elenco está vazio" /> : (
          <Async query={club}>{() => <Async query={votes}>{() => (
            <Box sx={{ display: 'grid', gap: 2.5, alignItems: 'start', gridTemplateColumns: isWide ? 'minmax(0, 1fr) 400px' : 'minmax(0, 1fr)' }}>
              <Box sx={alignSx(isNarrow)}><DataTable
                rows={championship.roster}
                getRowId={(row) => row.person.id}
                aria-label="Elenco"
                search={championship.roster.length > 8 ? { label: 'Buscar jogador' } : false}
                icon={false}
                pagination={false}
                table={{
                  onRowClick: (row) => setSelectedId(row.person.id),
                  rowStyle: (row) => (isWide && row === selected ? { backgroundColor: soft } : undefined),
                }}
                columns={[
                  {
                    id: 'name', header: 'Jogador', rowHeader: true, minWidth: 150, value: (row) => row.person.name,
                    // O clique sobe para a linha. O botão existe para quem usa o teclado.
                    render: (row) => (
                      <ButtonBase aria-label={`Ver a ficha de ${row.person.name}`} aria-pressed={isWide ? row === selected : undefined}>
                        <Stack direction="row" sx={{ gap: 1.25, alignItems: 'center', textAlign: 'left' }}>
                          <Avatar name={row.person.name} src={row.person.photoUrl ?? undefined} size={34} fontSize={13} decorative />
                          <Box>
                            <Typography fontSize={14} fontWeight={600}>{row.person.name}</Typography>
                            {isNarrow && <Typography fontSize={12} textColor="text.secondary">{kindLabel[row.kind]} · {formatOverall(overallOf(ratingsOf(row)?.skills))}</Typography>}
                          </Box>
                        </Stack>
                      </ButtonBase>
                    ),
                  },
                  ...(isNarrow ? [] : [
                    { id: 'kind', header: 'Tipo', width: 180, searchable: false, value: (row) => kindLabel[row.kind], render: (row) => kindLabel[row.kind] },
                    { id: 'overall', header: 'Média', align: 'center', width: 96, searchable: false, value: (row) => overallOf(ratingsOf(row)?.skills) ?? 0, render: (row) => <strong>{formatOverall(overallOf(ratingsOf(row)?.skills))}</strong> },
                  ] satisfies DataTableColumn<RosterPlayer>[]),
                  {
                    id: 'vote', header: 'Avaliação', align: 'right', width: isNarrow ? 90 : 130, searchable: false, sortable: false,
                    render: (row) => {
                      const target = ratingsOf(row)
                      if (row.person.id === championship.myId) return 'você'
                      return target && club.data && (
                        <Button size="small" variant="outlined" aria-label={`Avaliar ${row.person.name}`} onClick={(event) => { event.stopPropagation(); setVoting(target) }}>Avaliar</Button>
                      )
                    },
                  },
                ]}
              /></Box>
              {isWide && selected && <Box sx={{ position: 'sticky', top: 16 }}><Card padding={20} borderRadius={12}>{profile(selected)}</Card></Box>}
            </Box>
          )}</Async>}</Async>
        )}
      </Section>
      {!isWide && selected && <SideDrawer title="Ficha do jogador" onClose={() => setSelectedId(null)}>{profile(selected)}</SideDrawer>}
      {voting && club.data && <SkillVoteDrawer clubId={championship.clubId} skills={club.data.skills} target={voting} onClose={() => setVoting(null)} />}
      {adding && (
        <FormDrawer
          title="Colocar no elenco" submitLabel="Colocar" pending={pending} disabled={people.length === 0} onClose={() => setAdding(false)}
          onSubmit={() => void run(async () => {
            // Um por vez: todos mudam o mesmo elenco, e a API recusa gravações simultâneas.
            for (const personId of people) {
              await (created.includes(personId) ? api.put(`${url}/${personId}`, { kind, positions: [], rating: null }) : api.post(url, { personId, kind }))
            }
          }, 'Elenco atualizado.').then((ok) => ok && setAdding(false))}
        >
          <Select label="Membros do clube" multiple searchable value={people} onChange={setPeople} options={available.map(({ person }) => ({ value: person.id, label: person.name }))} />
          <GuestField clubId={championship.clubId} onCreated={(id) => { setCreated((ids) => [...ids, id]); setPeople((ids) => [...ids, id]) }} />
          <Select label="Entram como" options={optionsOf(kindLabel)} value={kind} onChange={(value) => value && setKind(value as PlayerKind)} />
        </FormDrawer>
      )}
      {removing && (
        <FormDrawer
          danger title={`Tirar ${removing.person.name} do elenco`} submitLabel="Tirar" pending={pending} onClose={() => setRemoving(null)}
          onSubmit={() => void run(() => api.delete(`${url}/${removing.person.id}`), `${removing.person.name} saiu do elenco.`).then((ok) => { if (ok) { setRemoving(null); setSelectedId(null) } })}
        >
          <Typography>A dupla é desfeita. Os jogos já disputados continuam no histórico.</Typography>
        </FormDrawer>
      )}
      {draft && (
        <FormDrawer
          title={`Editar ${draft.person.name}`} submitLabel="Salvar" pending={pending} onClose={() => setDraft(null)}
          onSubmit={() => void run(() => api.put(`${url}/${draft.person.id}`, { kind: draft.kind, positions: draft.positions, rating: draft.rating }), 'Jogador atualizado.').then((ok) => ok && setDraft(null))}
        >
          <Select label="Tipo" options={optionsOf(kindLabel)} value={draft.kind} onChange={(value) => value && setDraft({ ...draft, kind: value as PlayerKind })} />
          <Select label="Posições" multiple value={draft.positions} onChange={(value) => setDraft({ ...draft, positions: value as Position[] })} options={championship.availablePositions.map((value) => ({ value, label: positionLabel[value] }))} />
          <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'center', gap: 2 }}>
            <Typography fontSize={14}>Nota geral (só a diretoria vê)</Typography>
            <Rating label="Nota geral" hideLabel value={draft.rating} onChange={(rating) => setDraft({ ...draft, rating })} />
          </Stack>
        </FormDrawer>
      )}
    </>
  )
}
