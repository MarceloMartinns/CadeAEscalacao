import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Avatar, RadarChart, Typography } from '@tessera-ts/assets'
import { AttributeList, DescriptionList } from '@tessera-ts/templates'
import type { ReactNode } from 'react'
import type { PersonSkills, PlayerProfile, SeasonProfiles, Skill } from '../api/types'
import { kindLabel, lateralityLabel, positionLabel } from '../lib/labels'

const MAX_SCORE = 5
/** Nomes longos encolheriam o desenho; o nome inteiro está na lista embaixo. */
const MAX_AXIS_LABEL = 13
const axisLabel = (name: string) => (name.length > MAX_AXIS_LABEL ? `${name.slice(0, MAX_AXIS_LABEL - 1).trimEnd()}…` : name)
export const formatScore = (value: number) => value.toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 1 })

/** Média geral: a média das habilidades que já têm voto. */
export function overallOf(skills: PersonSkills['skills'] | undefined): number | null {
  const averages = (skills ?? []).flatMap((s) => (s.average === null ? [] : [s.average]))
  return averages.length === 0 ? null : averages.reduce((sum, value) => sum + value, 0) / averages.length
}

export const formatOverall = (overall: number | null) => (overall === null ? '–' : formatScore(overall))

/** Dados do cadastro que importam na modalidade. */
function physicalItems({ age, weightKg, heightCm, preferredFoot, preferredHand }: PlayerProfile, usesFeet: boolean) {
  return [
    { label: 'Idade', value: age !== null && `${age} anos` },
    { label: 'Altura', value: heightCm !== null && `${(heightCm / 100).toLocaleString('pt-BR', { minimumFractionDigits: 2 })} m` },
    { label: 'Peso', value: weightKg !== null && `${weightKg.toLocaleString('pt-BR')} kg` },
    ...(usesFeet ? [{ label: 'Pé', value: preferredFoot && lateralityLabel[preferredFoot] }] : []),
    { label: 'Mão', value: preferredHand && lateralityLabel[preferredHand] },
  ]
}

interface SkillProfileProps {
  name: string
  photoUrl: string | null
  season: SeasonProfiles
  /** Sem ele, a pessoa não é do clube nem jogou o campeonato. */
  player?: PlayerProfile
  skills: Skill[]
  ratings: PersonSkills['skills'] | undefined
  children?: ReactNode
}

function Average({ label, value }: { label: string; value: number | null }) {
  return (
    <Box sx={{ width: 62, textAlign: 'center' }}>
      <Typography fontSize={30} fontWeight={700} textColor="primary.main">{formatOverall(value)}</Typography>
      <Typography fontSize={12} textColor="text.secondary">{label}</Typography>
    </Box>
  )
}

/** Ficha do jogador: dados do cadastro, médias, radar e uma barra por habilidade. */
export function SkillProfile({ name, photoUrl, season, player, skills, ratings, children }: SkillProfileProps) {
  const averages = skills.map((skill) => ({ label: skill.name, value: ratings?.find((r) => r.skillId === skill.id)?.average ?? null }))
  const overall = overallOf(ratings)
  const details = [player?.kind && kindLabel[player.kind], player?.positions.map((p) => positionLabel[p]).join(', ')].filter(Boolean).join(' · ')

  return (
    <Stack sx={{ gap: 2 }}>
      <Stack direction="row" sx={{ gap: 1.5, alignItems: 'center' }}>
        <Avatar name={name} src={photoUrl ?? undefined} size={52} decorative />
        <Box sx={{ flex: 1, minWidth: 0 }}>
          <Typography component="h3" fontSize={18} fontWeight={700}>{name}</Typography>
          {details && <Typography component="div" fontSize={14} textColor="text.secondary">{details}</Typography>}
        </Box>
        <Average label="média geral" value={overall} />
        <Average label="média temporada" value={player?.seasonAverage ?? null} />
      </Stack>
      {player?.person.hasAccount
        ? <DescriptionList columns={3} gap={10} fontSize={14} items={physicalItems(player, season.usesFeet)} />
        : <Typography fontSize={14} textColor="text.secondary">Sem cadastro no sistema: idade, altura, peso, pé e mão aparecem quando a pessoa criar a conta.</Typography>}
      {averages.length >= 3 && (
        // Sem a tabela escondida: a lista logo abaixo já tem os mesmos valores.
        <RadarChart title={`Gráfico das habilidades de ${name}`} axes={averages.map(({ label }) => axisLabel(label))} series={[{ label: name, data: averages.map(({ value }) => value) }]} max={MAX_SCORE} size={200} dataTable={false} />
      )}
      {overall === null && <Typography fontSize={14} textColor="text.secondary">Ninguém avaliou {name} ainda.</Typography>}
      <AttributeList items={averages.map(({ label, value }) => ({ label, value: value ?? 'sem votos' }))} max={MAX_SCORE} formatValue={formatScore} />
      {children}
    </Stack>
  )
}
