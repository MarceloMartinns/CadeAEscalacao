import Stack from '@mui/material/Stack'
import { Button, Select, Typography } from '@tessera-ts/assets'
import { IconActionButton } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction } from '../../api/client'
import type { ChampionshipPlayer } from '../../api/types'
import { FormDrawer } from '../../components/SideDrawer'
import { PlayerButton } from '../../components/PlayerProfile'
import { Columns, Row, Rows, Section } from '../../components/Section'
import { positionLabel } from '../../lib/labels'
import type { ChampionshipTabProps } from './ChampionshipPage'

const describe = (player: ChampionshipPlayer) => [
  player.person.name,
  player.positions.map((p) => positionLabel[p]).join('/'),
  player.rating === null ? '' : `nota ${player.rating}`,
].filter(Boolean).join(' · ')

/** Quanto menor, mais parecidos: diferença de nota, com desconto por posição em comum. */
function distance(a: ChampionshipPlayer, b: ChampionshipPlayer) {
  const rating = a.rating === null || b.rating === null ? 2.5 : Math.abs(a.rating - b.rating)
  return rating - (a.positions.some((p) => b.positions.includes(p)) ? 1.5 : 0)
}

export function PairsTab({ championship }: ChampionshipTabProps) {
  const { run, pending } = useAction()
  const [creating, setCreating] = useState(false)
  const [firstId, setFirstId] = useState<string | null>(null)
  const [secondId, setSecondId] = useState<string | null>(null)
  const { isBoard, players, pairs, rotation } = championship
  const url = `/api/championships/${championship.id}`
  const nameButton = (personId: string) => {
    const person = players.find((p) => p.person.id === personId)?.person
    return person && <PlayerButton scope={{ clubId: championship.clubId, championshipId: championship.id }} person={person}><Typography component="span" fontWeight={600}>{person.name}</Typography></PlayerButton>
  }
  const name = new Map(players.map(({ person }) => [person.id, person.name]))
  const single = players.filter((p) => p.partnerId === null)
  const regularsWithoutPair = single.filter((p) => p.kind === 'Regular')
  const first = single.find((p) => p.person.id === firstId)
  const candidates = single.filter((p) => p !== first).sort((a, b) => (first ? distance(first, a) - distance(first, b) : 0))

  function move(index: number, step: -1 | 1) {
    const personIds = [...rotation]
    ;[personIds[index], personIds[index + step]] = [personIds[index + step], personIds[index]]
    void run(() => api.put(`${url}/rotation`, { personIds }))
  }

  return (
    <>
      <Columns>
      <Section
        title="Duplas"
        icon="groups"
        description="Pessoas de nível e posição parecidos. Quando uma escala, a outra escolhe em que time joga."
        actions={isBoard && <Button disabled={single.length < 2} onClick={() => { setFirstId(null); setSecondId(null); setCreating(true) }}>Formar dupla</Button>}
      >
        {pairs.length === 0 ? <Typography textColor="text.secondary">Nenhuma dupla formada.</Typography> : (
          <Rows label="Duplas">
            {pairs.map((pair) => (
              <Row key={pair.id} end={isBoard && (
                <Button size="small" variant="text" textColor="error.main" disabled={pending} aria-label={`Desfazer dupla ${name.get(pair.firstId)} e ${name.get(pair.secondId)}`} onClick={() => void run(() => api.delete(`${url}/pairs/${pair.id}`), 'Dupla desfeita.')}>Desfazer</Button>
              )}>
                {nameButton(pair.firstId)}<span>e</span>{nameButton(pair.secondId)}
              </Row>
            ))}
          </Rows>
        )}
        {regularsWithoutPair.length > 0 && (
          <Typography fontSize={14} textColor="text.secondary" margin="16px 0 0">
            Mensalistas sem dupla: {regularsWithoutPair.map((p) => p.person.name).join(', ')}. Quando escalarem, a diretoria indica a dupla do dia.
          </Typography>
        )}
      </Section>
      <Section title="Rodízio de quem escala" icon="refresh" description="Escala o primeiro da fila que estiver no jogo; depois, vai para o fim. Quem falta mantém o lugar.">
        <Rows label="Fila de quem escala">
          {rotation.map((personId, index) => (
            <Row key={personId} end={isBoard && (
              <Stack direction="row" spacing={0.5}>
                <IconActionButton action={{ icon: 'arrowUp', label: `Subir ${name.get(personId)}`, variant: 'plain', disabled: pending || index === 0, onClick: () => move(index, -1) }} />
                <IconActionButton action={{ icon: 'arrowDown', label: `Descer ${name.get(personId)}`, variant: 'plain', disabled: pending || index === rotation.length - 1, onClick: () => move(index, 1) }} />
              </Stack>
            )}>
              <Typography textColor="text.secondary" width={28}>{index + 1}º</Typography>
              {nameButton(personId)}
            </Row>
          ))}
        </Rows>
      </Section>
      </Columns>
      {creating && (
        <FormDrawer
          title="Formar dupla" submitLabel="Formar dupla" pending={pending} disabled={!firstId || !secondId} onClose={() => setCreating(false)}
          onSubmit={() => void run(() => api.post(`${url}/pairs`, { firstId, secondId }), 'Dupla formada.').then((ok) => ok && setCreating(false))}
        >
          <Select label="Primeira pessoa" searchable value={firstId} onChange={(value) => { setFirstId(value); setSecondId(null) }} options={single.map((p) => ({ value: p.person.id, label: describe(p) }))} />
          <Select label="Segunda pessoa" searchable disabled={!firstId} value={secondId} onChange={setSecondId} helperText="Os mais parecidos em nota e posição aparecem primeiro." options={candidates.map((p) => ({ value: p.person.id, label: describe(p) }))} />
        </FormDrawer>
      )}
    </>
  )
}
