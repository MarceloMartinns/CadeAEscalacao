import Stack from '@mui/material/Stack'
import { Button, Chip, TextField } from '@tessera-ts/assets'
import { DataTable } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { PersonSkills } from '../../api/types'
import { Async } from '../../components/Async'
import { Section } from '../../components/Section'
import { SkillVoteDrawer } from '../../components/SkillVoteDrawer'
import type { ClubTabProps } from './ClubPage'

export function SkillsTab({ club, isBoard }: ClubTabProps) {
  const votes = useGet<PersonSkills[]>(`/api/clubs/${club.id}/votes`)
  const { run, pending } = useAction()
  const [voting, setVoting] = useState<PersonSkills | null>(null)
  const [name, setName] = useState('')

  return (
    <>
      <Section title="Avaliação do elenco" icon="star" description="Cada membro dá nota de 1 a 5. O voto é secreto; todos veem só a média.">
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

      {isBoard && (
        <Section title="Habilidades avaliadas" icon="settings" description="Excluir uma habilidade tira as notas dela da tela.">
          <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap', mb: 2 }}>
            {club.skills.map((skill) => (
              <Chip key={skill.id} size="medium" label={skill.name} deleteLabel={`Excluir ${skill.name}`} onDelete={() => void run(() => api.delete(`/api/clubs/${club.id}/skills/${skill.id}`), `${skill.name} excluída.`)} />
            ))}
          </Stack>
          <form onSubmit={(event) => {
            event.preventDefault()
            void run(() => api.post(`/api/clubs/${club.id}/skills`, { name }), 'Habilidade criada.').then((ok) => ok && setName(''))
          }}>
            <Stack direction="row" spacing={1} sx={{ maxWidth: 420 }}>
              <TextField label="Nova habilidade" size="small" value={name} onChange={setName} maxLength={40} />
              <Button type="submit" variant="outlined" disabled={pending || !name.trim()}>Criar</Button>
            </Stack>
          </form>
        </Section>
      )}

      {voting && <SkillVoteDrawer clubId={club.id} skills={club.skills} target={voting} onClose={() => setVoting(null)} />}
    </>
  )
}
