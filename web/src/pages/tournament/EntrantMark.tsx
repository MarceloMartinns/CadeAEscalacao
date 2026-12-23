import { Avatar } from '@tessera-ts/assets'
import type { Entrant } from '../../api/types'
import { TeamColor } from '../../components/TeamColor'

/** Cor da camisa da equipe, foto da pessoa ou escudo do clube. É só visual: o nome fica ao lado. */
export function EntrantMark({ entrant, size = 24 }: { entrant: Entrant; size?: number }) {
  if (entrant.color && !entrant.clubId) return <TeamColor color={entrant.color} />
  return <Avatar name={entrant.name} src={entrant.imageUrl ?? undefined} size={size} fontSize={Math.round(size * 0.4)} decorative />
}
