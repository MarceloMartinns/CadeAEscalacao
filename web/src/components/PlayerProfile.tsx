import { ButtonBase } from '@tessera-ts/assets'
import { useState, type ReactNode } from 'react'
import { useGet } from '../api/client'
import type { ChampionshipDetails, ClubDetails, GameEntry, Person, PersonSkills, SeasonProfiles } from '../api/types'
import { Async } from './Async'
import { ReportImage } from './ReportImage'
import { Row } from './Section'
import { SideDrawer } from './SideDrawer'
import { SkillProfile } from './SkillProfile'

/** Onde a ficha é vista: o campeonato define a modalidade e a temporada define a média dos jogos. */
export interface ProfileScope {
  clubId: string
  /** Sem ele, a ficha é a do clube, com a temporada atual de todos os campeonatos. */
  championshipId?: string
  /** Sem ela, vale a temporada atual. */
  seasonId?: string
}

/** A ficha vista num jogo usa a temporada dele, e não a atual. */
export const seasonIdOn = (date: string, championship?: ChampionshipDetails) => championship?.seasons.find((s) => s.startsOn <= date && s.endsOn >= date)?.id

interface PlayerProfileProps extends ProfileScope {
  person: Person
  children?: ReactNode
}

/** Ficha do jogador: dados do cadastro, média geral, média da temporada e habilidades. */
export function PlayerProfile({ clubId, championshipId, seasonId, person, children }: PlayerProfileProps) {
  const club = useGet<ClubDetails>(`/api/clubs/${clubId}`)
  const votes = useGet<PersonSkills[]>(`/api/clubs/${clubId}/votes`)
  const season = useGet<SeasonProfiles>(championshipId ? `/api/championships/${championshipId}/profiles${seasonId ? `?seasonId=${seasonId}` : ''}` : `/api/clubs/${clubId}/profiles`)
  return (
    <Async query={club}>{({ skills }) => (
      <Async query={votes}>{(people) => (
        <Async query={season}>{(data) => (
          <>
          <SkillProfile name={person.name} photoUrl={person.photoUrl} season={data} player={data.players.find((p) => p.person.id === person.id)} skills={skills} ratings={people.find((p) => p.person.id === person.id)?.skills}>{children}</SkillProfile>
          <ReportImage personId={person.id} name={person.name} imageUrl={person.photoUrl} />
          </>
        )}</Async>
      )}</Async>
    )}</Async>
  )
}

/** Ficha aberta por cima da tela, à direita. Monte só quando estiver aberta. */
export function PlayerDrawer({ onClose, ...profile }: PlayerProfileProps & { onClose: () => void }) {
  return <SideDrawer title="Ficha do jogador" onClose={onClose}><PlayerProfile {...profile} /></SideDrawer>
}

/** Nome (ou outro conteúdo) que abre a ficha do jogador. */
export function PlayerButton({ scope, person, children }: { scope: ProfileScope; person: Person; children: ReactNode }) {
  const [isOpen, setIsOpen] = useState(false)
  return (
    <>
      <ButtonBase aria-haspopup="dialog" textAlign="start" borderRadius={6} onClick={() => setIsOpen(true)}>{children}</ButtonBase>
      {isOpen && <PlayerDrawer {...scope} person={person} onClose={() => setIsOpen(false)} />}
    </>
  )
}

export const nameOf = (entry?: GameEntry) => entry?.person?.name ?? 'Goleiro de aluguel'

/** Linha de um jogador do jogo. Clicar abre a ficha; goleiro de aluguel não tem ficha. */
export function PlayerRow({ entry, scope, end, children }: { entry: GameEntry; scope: ProfileScope; end?: ReactNode; children: ReactNode }) {
  const [isOpen, setIsOpen] = useState(false)
  return (
    <>
      <Row person={entry.person ?? { name: nameOf(entry) }} end={end} onOpen={entry.person ? () => setIsOpen(true) : undefined}>{children}</Row>
      {isOpen && entry.person && <PlayerDrawer {...scope} person={entry.person} onClose={() => setIsOpen(false)} />}
    </>
  )
}
