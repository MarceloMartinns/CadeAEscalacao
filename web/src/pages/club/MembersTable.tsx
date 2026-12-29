import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { useTheme } from '@mui/material/styles'
import useMediaQuery from '@mui/material/useMediaQuery'
import { Avatar, Button, ButtonBase, Card, Chip, Typography } from '@tessera-ts/assets'
import { DataTable, type DataTableColumn } from '@tessera-ts/templates'
import { useState, type ReactNode } from 'react'
import { useGet } from '../../api/client'
import type { ClubDetails, ClubMember, PersonSkills } from '../../api/types'
import { Async } from '../../components/Async'
import { PlayerProfile } from '../../components/PlayerProfile'
import { SideDrawer } from '../../components/SideDrawer'
import { formatOverall, overallOf } from '../../components/SkillProfile'
import { SkillVoteDrawer } from '../../components/SkillVoteDrawer'
import { kindLabel, roleLabel } from '../../lib/labels'
import { useBrand } from '../../theme/brand'

interface MembersTableProps {
  club: ClubDetails
  /** Os que passaram na busca. */
  members: ClubMember[]
  /** Botões no pé da ficha. */
  renderActions: (member: ClubMember) => ReactNode
}

/** Primeiro os mensalistas, depois os suplentes, cada grupo em ordem alfabética. Grupo vazio não aparece. */
function groupsOf(members: ClubMember[]) {
  const sorted = members.toSorted((a, b) => a.person.name.localeCompare(b.person.name, 'pt-BR'))
  return [
    { title: 'Mensalistas', rows: sorted.filter((m) => m.kind === 'Regular') },
    { title: 'Suplentes', rows: sorted.filter((m) => m.kind !== 'Regular') },
  ].filter(({ rows }) => rows.length > 0)
}

/** Membros com tipo, média e avaliação. A ficha fica ao lado da tabela quando cabe; senão, abre por cima. */
export function MembersTable({ club, members, renderActions }: MembersTableProps) {
  const { soft } = useBrand()
  const votes = useGet<PersonSkills[]>(`/api/clubs/${club.id}/votes`)
  const isWide = useMediaQuery(useTheme().breakpoints.up('lg'), { noSsr: true })
  const isNarrow = useMediaQuery('(max-width: 599px)', { noSsr: true })
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [voting, setVoting] = useState<PersonSkills | null>(null)

  const groups = groupsOf(members)
  const ratingsOf = (member: ClubMember) => votes.data?.find((v) => v.person.id === member.person.id)
  const overall = (member: ClubMember) => overallOf(ratingsOf(member)?.skills)
  const selected = members.find((m) => m.person.id === selectedId) ?? (isWide ? groups[0]?.rows[0] : undefined)
  const profile = (member: ClubMember) => <PlayerProfile clubId={club.id} person={member.person}>{renderActions(member)}</PlayerProfile>

  const columns: DataTableColumn<ClubMember>[] = [
    {
      id: 'name', header: 'Membro', rowHeader: true, minWidth: 150, value: (row) => row.person.name,
      // O clique sobe para a linha. O botão existe para quem usa o teclado.
      render: (row) => (
        <ButtonBase aria-label={`Ver a ficha de ${row.person.name}`} aria-pressed={isWide ? row === selected : undefined}>
          <Stack direction="row" sx={{ gap: 1.25, alignItems: 'center', textAlign: 'left' }}>
            <Avatar name={row.person.name} src={row.person.photoUrl ?? undefined} size={34} fontSize={13} decorative />
            <Box>
              <Stack direction="row" sx={{ gap: 0.75, alignItems: 'center', flexWrap: 'wrap' }}>
                <Typography fontSize={14} fontWeight={600}>{row.person.name}</Typography>
                {row.role !== 'Member' && <Chip label={roleLabel[row.role]} color="success" />}
                {!row.person.hasAccount && <Chip label="Sem conta" color="neutral" />}
              </Stack>
              {isNarrow
                ? <Typography fontSize={12} textColor="text.secondary">{kindLabel[row.kind]} · {formatOverall(overall(row))}</Typography>
                : row.person.fullName && <Typography fontSize={12} textColor="text.secondary">{row.person.fullName}</Typography>}
            </Box>
          </Stack>
        </ButtonBase>
      ),
    },
    ...(isNarrow ? [] : [
      { id: 'kind', header: 'Tipo', width: 180, value: (row) => kindLabel[row.kind], render: (row) => kindLabel[row.kind] },
      { id: 'overall', header: 'Média', align: 'center', width: 96, value: (row) => overall(row) ?? 0, render: (row) => <strong>{formatOverall(overall(row))}</strong> },
    ] satisfies DataTableColumn<ClubMember>[]),
    {
      id: 'vote', header: 'Avaliação', align: 'right', width: isNarrow ? 90 : 130, sortable: false,
      render: (row) => {
        const target = ratingsOf(row)
        if (row.person.id === club.myId) return 'você'
        return target && (
          <Button size="small" variant="outlined" aria-label={`Avaliar ${row.person.name}`} onClick={(event) => { event.stopPropagation(); setVoting(target) }}>Avaliar</Button>
        )
      },
    },
  ]

  return (
    <Async query={votes}>{() => (
      <>
        <Box sx={{ display: 'grid', gap: 2.5, alignItems: 'start', gridTemplateColumns: isWide ? 'minmax(0, 1fr) 400px' : 'minmax(0, 1fr)' }}>
          <Stack sx={{ gap: 2.5, minWidth: 0 }}>
            {groups.map(({ title, rows }) => (
              <Box key={title}>
                <Typography component="h3" fontSize={15} fontWeight={700} margin="0 0 8px">{title} ({rows.length})</Typography>
                <DataTable
                  rows={rows}
                  getRowId={(row) => row.person.id}
                  aria-label={title}
                  search={false}
                  icon={false}
                  pagination={false}
                  table={{
                    onRowClick: (row) => setSelectedId(row.person.id),
                    rowStyle: (row) => (isWide && row === selected ? { backgroundColor: soft } : undefined),
                  }}
                  columns={columns}
                />
              </Box>
            ))}
          </Stack>
          {isWide && selected && <Box sx={{ position: 'sticky', top: 16 }}><Card padding={20} borderRadius={12}>{profile(selected)}</Card></Box>}
        </Box>
        {!isWide && selected && <SideDrawer title="Ficha do jogador" onClose={() => setSelectedId(null)}>{profile(selected)}</SideDrawer>}
        {voting && <SkillVoteDrawer clubId={club.id} skills={club.skills} target={voting} onClose={() => setVoting(null)} />}
      </>
    )}</Async>
  )
}
