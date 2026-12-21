import { Button } from '@tessera-ts/assets'
import { api, useAction } from '../api/client'

interface Props {
  clubId: string
  friendlyId: string
  /** Para o leitor de tela saber de qual amistoso é o botão. */
  opponentName: string
  /** Minha resposta; nula enquanto não respondi. */
  isGoing: boolean | null
}

/** Resposta de quem é do clube ao amistoso: põe o nome na lista ou avisa que não vai. */
export function AttendanceButtons({ clubId, friendlyId, opponentName, isGoing }: Props) {
  const { run, pending } = useAction()
  const answer = (going: boolean) => void run(
    () => api.put(`/api/clubs/${clubId}/friendlies/${friendlyId}/attendance`, { isGoing: going }),
    going ? 'Seu nome está na lista.' : 'Você avisou que não vai.',
  )
  return (
    <>
      {isGoing !== true && <Button size="small" disabled={pending} aria-label={`Colocar meu nome no amistoso contra ${opponentName}`} onClick={() => answer(true)}>Colocar meu nome</Button>}
      {isGoing !== false && <Button size="small" variant="outlined" disabled={pending} aria-label={`Não vou no amistoso contra ${opponentName}`} onClick={() => answer(false)}>Não vou</Button>}
    </>
  )
}
