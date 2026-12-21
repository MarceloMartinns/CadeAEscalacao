import { DatePicker, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction } from '../../api/client'
import type { ChampionshipDetails, GameDaySummary } from '../../api/types'
import { FormDrawer } from '../../components/SideDrawer'
import { formatDate, formatLongDate, parseDate, toIsoDate } from '../../lib/format'

type Seasons = ChampionshipDetails['seasons']

const isValid = (date: Date | null): date is Date => date !== null && !Number.isNaN(date.getTime())

/** Jogo fora da temporada não contaria na classificação; a API também recusa. */
export const isInSeason = (date: Date | null, seasons: Seasons): date is Date =>
  isValid(date) && seasons.some((s) => s.startsOn <= toIsoDate(date) && toIsoDate(date) <= s.endsOn)

/** Data do jogo, com o aviso de quando ela cai fora da temporada. */
export function GameDateField({ value, onChange, seasons }: { value: Date | null; onChange: (date: Date | null) => void; seasons: Seasons }) {
  const isOutside = isValid(value) && !isInSeason(value, seasons)
  const periods = seasons.map((s) => `${s.name} (${formatDate(s.startsOn)} a ${formatDate(s.endsOn)})`).join(', ')
  return (
    <DatePicker
      label="Data do jogo" required value={value} onChange={onChange} error={isOutside}
      helperText={isOutside ? `Fora da temporada${periods && `: ${periods}`}. Para jogar nesta data, mude o fim da temporada ou crie outra na aba Configuração.` : undefined}
    />
  )
}

/** Muda a data de um jogo. Monte só quando estiver aberto. */
export function GameDateDrawer({ game, seasons, onClose }: { game: Pick<GameDaySummary, 'id' | 'date' | 'status'>; seasons: Seasons; onClose: () => void }) {
  const { run, pending } = useAction()
  const [date, setDate] = useState<Date | null>(() => parseDate(game.date))
  const canSave = isInSeason(date, seasons) && toIsoDate(date) !== game.date
  return (
    <FormDrawer
      title="Alterar a data do jogo" submitLabel="Salvar data" pending={pending} disabled={!canSave} onClose={onClose}
      onSubmit={() => void run(() => api.put(`/api/game-days/${game.id}/date`, { date: toIsoDate(date!) }), 'Data alterada.').then((ok) => ok && onClose())}
    >
      <Typography>Data atual: <strong>{formatLongDate(game.date)}</strong></Typography>
      <GameDateField value={date} onChange={setDate} seasons={seasons} />
      <Typography fontSize={14} textColor="text.secondary">
        {game.status === 'Finished' ? 'O placar, os times e os votos continuam iguais. A classificação e o prazo da votação seguem a data nova.' : 'A lista, o professor e os times continuam iguais.'}
      </Typography>
    </FormDrawer>
  )
}
