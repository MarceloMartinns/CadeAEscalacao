import Stack from '@mui/material/Stack'
import { Button, Checkbox, DatePicker, NumberField, Select, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction } from '../../api/client'
import type { ClubDetails, ExpenseSplit } from '../../api/types'
import { GuestField } from '../../components/GuestField'
import { FormDrawer, SideDrawer } from '../../components/SideDrawer'
import { formatDate, formatMoney, parseDate, toIsoDate } from '../../lib/format'
import { peopleOptions } from '../../lib/people'

/** Cria um rateio ou refaz a divisão. */
export function SplitForm({ club, regularIds, split, onClose }: { club: ClubDetails; regularIds: string[]; split?: ExpenseSplit; onClose: () => void }) {
  const { run, pending } = useAction()
  const [title, setTitle] = useState(split?.title ?? '')
  const [date, setDate] = useState<Date | null>(split ? parseDate(split.date) : new Date())
  const [total, setTotal] = useState<number | null>(split?.total ?? null)
  const [personIds, setPersonIds] = useState(split?.shares.map((s) => s.person.id) ?? [])
  // Quem saiu do clube continua nos rateios em que já estava.
  const people = new Map([...club.members, ...(split?.shares ?? [])].map(({ person }) => [person.id, person]))

  return (
    <FormDrawer
      title={split ? 'Editar rateio' : 'Novo rateio'} submitLabel={split ? 'Salvar' : 'Criar rateio'} pending={pending} disabled={!title.trim() || !date || !total || personIds.length === 0} onClose={onClose}
      onSubmit={() => {
        const body = { title: title.trim(), date: toIsoDate(date!), total, personIds }
        void run(() => (split ? api.put(`/api/splits/${split.id}`, body) : api.post(`/api/clubs/${club.id}/finance/splits`, body)), split ? 'Rateio salvo.' : 'Rateio criado.').then((ok) => ok && onClose())
      }}
    >
      <TextField label="Rateio" required value={title} onChange={setTitle} maxLength={80} helperText='Ex.: "Churrasco de fim de ano".' />
      <NumberField label="Valor total" required min={0} max={100000} decimals={2} showButtons={false} unit="reais" value={total} onChange={setTotal} />
      <DatePicker label="Dia" required value={date} onChange={setDate} />
      <Select
        label="Quem divide" required multiple searchable value={personIds} onChange={setPersonIds} noOptionsText="Ninguém com esse nome"
        options={peopleOptions(people.values(), regularIds)}
      />
      <GuestField clubId={club.id} onCreated={(id) => setPersonIds((ids) => [...ids, id])} />
      {total && personIds.length > 0 ? <Typography fontWeight={700}>{formatMoney(total / personIds.length)} para cada um</Typography> : null}
    </FormDrawer>
  )
}

/** Um rateio, para a diretoria marcar quem pagou. */
export function SplitDrawer({ club, regularIds, split, onClose }: { club: ClubDetails; regularIds: string[]; split: ExpenseSplit; onClose: () => void }) {
  const { run, pending } = useAction()
  const [mode, setMode] = useState<'shares' | 'edit' | 'delete'>('shares')
  if (mode === 'edit') return <SplitForm club={club} regularIds={regularIds} split={split} onClose={() => setMode('shares')} />
  if (mode === 'delete') {
    return (
      <FormDrawer
        title="Apagar rateio" submitLabel="Apagar" danger pending={pending} onClose={() => setMode('shares')}
        onSubmit={() => void run(() => api.delete(`/api/splits/${split.id}`), 'Rateio apagado.').then((ok) => ok && onClose())}
      >
        <Typography>O rateio "{split.title}" e as marcas de quem pagou vão sumir. Não dá para desfazer.</Typography>
      </FormDrawer>
    )
  }

  const missing = split.shares.filter((s) => !s.isPaid).reduce((sum, s) => sum + s.amount, 0)
  return (
    <SideDrawer title={split.title} onClose={onClose} footer={<Button variant="text" onClick={onClose}>Fechar</Button>}>
      <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>
        <Button size="small" variant="outlined" onClick={() => setMode('edit')}>Editar rateio</Button>
        <Button size="small" variant="text" onClick={() => setMode('delete')}>Apagar rateio</Button>
      </Stack>
      <Typography>{formatDate(split.date)} · {formatMoney(split.total)}{missing > 0 ? ` · faltam ${formatMoney(missing)}` : ' · tudo pago'}</Typography>
      <Typography component="h3" fontSize={16} fontWeight={700}>Quem já pagou</Typography>
      <Stack role="group" aria-label="Quem já pagou">
        {split.shares.map(({ person, amount, isPaid }) => (
          <Checkbox
            key={person.id} checked={isPaid} disabled={pending} label={`${person.name} · ${formatMoney(amount)}`}
            onChange={(checked) => void run(() => api.put(`/api/splits/${split.id}/people/${person.id}/paid`, { isPaid: checked }))}
          />
        ))}
      </Stack>
    </SideDrawer>
  )
}
