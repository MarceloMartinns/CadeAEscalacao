import { DatePicker } from '@tessera-ts/assets'
import { toIsoDate } from '../lib/format'

/** Início e fim enquanto a pessoa preenche. */
export interface PeriodDraft { startsOn: Date | null; endsOn: Date | null }

const isDate = (date: Date | null): date is Date => date !== null && !Number.isNaN(date.getTime())

/** Datas prontas para a API, ou `null` enquanto faltar uma delas ou o fim vier antes do início. */
export function toPeriod({ startsOn, endsOn }: PeriodDraft) {
  if (!isDate(startsOn) || !isDate(endsOn)) return null
  const period = { startsOn: toIsoDate(startsOn), endsOn: toIsoDate(endsOn) }
  return period.startsOn <= period.endsOn ? period : null
}

/** Dois campos, para usar dentro da grade do formulário. */
export function PeriodFields({ value, onChange }: { value: PeriodDraft; onChange: (value: PeriodDraft) => void }) {
  const isInverted = isDate(value.startsOn) && isDate(value.endsOn) && toPeriod(value) === null
  return (
    <>
      <DatePicker label="Data de início" required value={value.startsOn} onChange={(startsOn) => onChange({ ...value, startsOn })} />
      <DatePicker
        label="Data de fim" required value={value.endsOn} onChange={(endsOn) => onChange({ ...value, endsOn })}
        error={isInverted} helperText={isInverted ? 'O fim não pode ser antes do início.' : undefined}
      />
    </>
  )
}
