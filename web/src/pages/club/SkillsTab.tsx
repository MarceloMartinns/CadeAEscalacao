import Stack from '@mui/material/Stack'
import { Button, Chip, TextField, Typography } from '@tessera-ts/assets'
import { DataTable } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { ClubDetails, PersonSkills } from '../../api/types'
import { Async } from '../../components/Async'
import { Section } from '../../components/Section'
import { SideDrawer } from '../../components/SideDrawer'
import { SkillVoteDrawer } from '../../components/SkillVoteDrawer'
import type { ClubTabProps } from './ClubPage'

export function SkillsTab({ club, isBoard }: ClubTabProps) {
  const votes = useGet<PersonSkills[]>(`/api/clubs/${club.id}/votes`)
  const [voting, setVoting] = useState<PersonSkills | null>(null)
  const [isDefining, setIsDefining] = useState(false)

  return (
    <>
      <Section
        title="Avaliação dos membros" icon="star" description="Cada membro dá nota de 1 a 5. O voto é secreto; todos veem só a média."
        actions={isBoard && <Button aria-haspopup="dialog" onClick={() => setIsDefining(true)}>Definir atributos</Button>}
      >
        <Async query={votes}>
          {(rows) => (
            <DataTable
              rows={rows}
              getRowId={(row) => row.person.id}
              search={{ label: 'Buscar jogador' }}
              icon={false}
              pagination={false}
              aria-label="Média das habilidades"
              columns={[
                { id: 'nome', header: 'Jogador', rowHeader: true, value: (row) => row.person.name, render: (row) => row.person.name },
                {
                  id: 'votar', header: 'Meu voto', sortable: false, searchable: false,
                  render: (row) => row.person.id === club.myId ? '–' : (
                    <Button size="small" variant="outlined" aria-label={`Avaliar ${row.person.name}`} onClick={() => setVoting(row)}>
                      {row.skills.some((s) => s.myScore !== null) ? 'Mudar' : 'Avaliar'}
                    </Button>
                  ),
                },
                ...club.skills.map((skill) => {
                  const of = (row: PersonSkills) => row.skills.find((s) => s.skillId === skill.id)
                  return {
                    id: skill.id, header: skill.name, align: 'center' as const, value: (row: PersonSkills) => of(row)?.average ?? -1, searchable: false,
                    render: (row: PersonSkills) => of(row)?.average?.toLocaleString('pt-BR', { minimumFractionDigits: 1 }) ?? '–',
                  }
                }),
              ]}
            />
          )}
        </Async>
      </Section>

      {isDefining && <SkillsDrawer club={club} onClose={() => setIsDefining(false)} />}
      {voting && <SkillVoteDrawer clubId={club.id} skills={club.skills} target={voting} onClose={() => setVoting(null)} />}
    </>
  )
}

/** A diretoria escolhe o que o clube avalia. Cada mudança vale na hora. */
function SkillsDrawer({ club, onClose }: { club: ClubDetails; onClose: () => void }) {
  const { run, pending } = useAction()
  const [name, setName] = useState('')
  const url = `/api/clubs/${club.id}/skills`

  return (
    <SideDrawer title="Habilidades avaliadas" onClose={onClose}>
      <Typography fontSize={14} textColor="text.secondary">Excluir uma habilidade tira as notas dela da tela.</Typography>
      <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>
        {club.skills.map((skill) => (
          <Chip key={skill.id} size="medium" label={skill.name} deleteLabel={`Excluir ${skill.name}`} onDelete={() => void run(() => api.delete(`${url}/${skill.id}`), `${skill.name} excluída.`)} />
        ))}
      </Stack>
      <form onSubmit={(event) => {
        event.preventDefault()
        void run(() => api.post(url, { name }), 'Habilidade criada.').then((ok) => ok && setName(''))
      }}>
        <Stack direction="row" spacing={1}>
          <TextField label="Nova habilidade" size="small" value={name} onChange={setName} maxLength={40} />
          <Button type="submit" variant="outlined" disabled={pending || !name.trim()}>Criar</Button>
        </Stack>
      </form>
    </SideDrawer>
  )
}
