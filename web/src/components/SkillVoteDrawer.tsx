import Stack from '@mui/material/Stack'
import { Rating, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction } from '../api/client'
import type { PersonSkills, Skill } from '../api/types'
import { FormDrawer } from './SideDrawer'

interface SkillVoteDrawerProps {
  clubId: string
  skills: Skill[]
  target: PersonSkills
  onClose: () => void
}

/** Dá de 1 a 5 estrelas em cada habilidade de um companheiro. Monte só quando estiver aberto. */
export function SkillVoteDrawer({ clubId, skills, target, onClose }: SkillVoteDrawerProps) {
  const { run, pending } = useAction()
  const [scores, setScores] = useState<Record<string, number>>(() => Object.fromEntries(target.skills.flatMap((s) => (s.myScore === null ? [] : [[s.skillId, s.myScore]]))))

  return (
    <FormDrawer
      title={`Avaliar ${target.person.name}`} submitLabel="Salvar avaliação" pending={pending} disabled={Object.keys(scores).length === 0} onClose={onClose}
      onSubmit={() => void run(
        () => api.put(`/api/clubs/${clubId}/votes/${target.person.id}`, { scores: Object.entries(scores).map(([skillId, score]) => ({ skillId, score })) }),
        'Avaliação salva.',
      ).then((ok) => ok && onClose())}
    >
      <Typography fontSize={14} textColor="text.secondary">Seu voto é secreto: todos veem só a média. Você pode mudar quando quiser.</Typography>
      {skills.map((skill) => (
        <Stack key={skill.id} direction="row" sx={{ gap: 2, justifyContent: 'space-between', alignItems: 'center' }}>
          <Typography fontWeight={600}>{skill.name}</Typography>
          <Rating label={skill.name} hideLabel value={scores[skill.id] ?? null} onChange={(value) => value && setScores((current) => ({ ...current, [skill.id]: value }))} />
        </Stack>
      ))}
    </FormDrawer>
  )
}
