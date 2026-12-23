import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, Checkbox, Chip, DatePicker, NumberField, Select, TextField, ToggleGroup, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { BilledChampionship, ClubDetails, ClubFinance, GameCharges, OpeningBalance, Statement } from '../../api/types'
import { Async } from '../../components/Async'
import { GuestField } from '../../components/GuestField'
import { FormDrawer } from '../../components/SideDrawer'
import { formatDate, formatMoney, parseDate, toIsoDate } from '../../lib/format'
import { peopleOptions } from '../../lib/people'

const MAX = 100000
const money = { min: 0, max: MAX, decimals: 2, showButtons: false, unit: 'reais' } as const

/** Quanto custa o jogo, a partir de quando cobrar e o prazo para sair da lista. */
export function BillingDrawer({ championships, onClose }: { championships: BilledChampionship[]; onClose: () => void }) {
  const { run, pending } = useAction()
  const [id, setId] = useState((championships.find((c) => c.billing) ?? championships[0]).id)
  const billing = championships.find((c) => c.id === id)!.billing
  const initial = (from: typeof billing) => ({
    startsOn: from ? parseDate(from.startsOn) : new Date(), noticeDays: from?.noticeDays ?? 2,
    regular: from?.regularPrice ?? null, guest: from?.guestPrice ?? null, priceFrom: new Date() as Date | null,
  })
  const [form, setForm] = useState<{ startsOn: Date | null; noticeDays: number | null; regular: number | null; guest: number | null; priceFrom: Date | null }>(() => initial(billing))
  const set = (change: Partial<typeof form>) => setForm({ ...form, ...change })
  const priceChanged = billing !== null && (form.regular !== billing.regularPrice || form.guest !== billing.guestPrice)
  const isReady = form.startsOn && form.noticeDays !== null && form.regular !== null && form.guest !== null && (!priceChanged || form.priceFrom)

  return (
    <FormDrawer
      title="Valores e regras" submitLabel={billing ? 'Salvar' : 'Ligar a cobrança'} pending={pending} disabled={!isReady} onClose={onClose}
      onSubmit={() => void run(() => api.put(`/api/championships/${id}/billing`, {
        startsOn: toIsoDate(form.startsOn!), noticeDays: form.noticeDays, regularPrice: form.regular, guestPrice: form.guest,
        priceFrom: priceChanged ? toIsoDate(form.priceFrom!) : null,
      }), billing ? 'Valores e regras salvos.' : 'Cobrança ligada.').then((ok) => ok && onClose())}
    >
      {championships.length > 1 && (
        <Select
          label="Campeonato" value={id} options={championships.map((c) => ({ value: c.id, label: c.name }))}
          onChange={(value) => {
            if (!value) return
            setId(value)
            setForm(initial(championships.find((c) => c.id === value)!.billing))
          }}
        />
      )}
      <NumberField label="Mensalista, por jogo" required {...money} value={form.regular} onChange={(regular) => set({ regular })} />
      <NumberField label="Avulso, por jogo" required {...money} value={form.guest} onChange={(guest) => set({ guest })} helperText="Vale para os suplentes, fixos ou esporádicos, quando jogam." />
      {priceChanged && <DatePicker label="Novos valores a partir de" required value={form.priceFrom} onChange={(priceFrom) => set({ priceFrom })} helperText="Os jogos antes deste dia continuam com o valor antigo." />}
      <DatePicker label="Cobrar jogos a partir de" required value={form.startsOn} onChange={(startsOn) => set({ startsOn })} helperText="Jogos anteriores não entram na conta: use os saldos iniciais para o que já existia." />
      <NumberField
        label="Prazo para sair sem pagar" required min={0} max={30} unit="dias antes" value={form.noticeDays} onChange={(noticeDays) => set({ noticeDays })}
        helperText="O mensalista que sair da lista depois do prazo paga o jogo."
      />
    </FormDrawer>
  )
}

const SIGNS = [{ value: 'debt', label: 'Deve' }, { value: 'credit', label: 'Tem saldo' }]

/** Saldo de cada pessoa quando o controle começou. */
export function OpeningsDrawer({ club, openings, onClose }: { club: ClubDetails; openings: OpeningBalance[]; onClose: () => void }) {
  const { run, pending } = useAction()
  const [date, setDate] = useState<Date | null>(new Date())
  const [items, setItems] = useState(() => new Map(openings.map((o) => [o.personId, { sign: o.amount < 0 ? 'debt' : 'credit', value: Math.abs(o.amount) as number | null, note: o.note }])))
  const set = (id: string, change: Partial<{ sign: string; value: number | null }>) =>
    setItems(new Map(items).set(id, { ...(items.get(id) ?? { sign: 'debt', value: null, note: null }), ...change }))

  return (
    <FormDrawer
      title="Saldos iniciais" submitLabel="Salvar saldos" pending={pending} disabled={!date} onClose={onClose}
      onSubmit={() => void run(() => api.put(`/api/clubs/${club.id}/finance/openings`, {
        date: toIsoDate(date!),
        // Vai junto quem já saiu do clube e tinha saldo: sem ele na lista, a API apagaria.
        items: [...items].filter(([, item]) => item.value).map(([personId, { sign, value, note }]) => ({ personId, amount: sign === 'debt' ? -value! : value, note })),
      }), 'Saldos iniciais salvos.').then((ok) => ok && onClose())}
    >
      <Typography textColor="text.secondary">Quanto cada um deve ou tem de saldo hoje, antes de o sistema começar a cobrar. Deixe em branco quem está zerado.</Typography>
      <DatePicker label="Saldo do dia" required value={date} onChange={setDate} />
      <Stack component="ul" aria-label="Saldos" sx={{ listStyle: 'none', m: 0, p: 0, gap: 2 }}>
        {club.members.map((m) => m.person).sort((a, b) => a.name.localeCompare(b.name)).map((person) => {
          const item = items.get(person.id)
          return (
            <Stack component="li" key={person.id} direction="row" sx={{ gap: 1, alignItems: 'center' }}>
              <Box sx={{ flex: 1, minWidth: 0 }}><NumberField label={person.name} {...money} value={item?.value ?? null} onChange={(value) => set(person.id, { value })} /></Box>
              <ToggleGroup size="small" label={`Situação de ${person.name}`} options={SIGNS} value={item?.sign ?? 'debt'} onChange={(sign) => sign && set(person.id, { sign })} />
            </Stack>
          )
        })}
      </Stack>
      <GuestField clubId={club.id} onCreated={() => undefined} />
    </FormDrawer>
  )
}

const ENTRY_KINDS = [
  { value: 'payment', label: 'Pagamento' },
  { value: 'credit', label: 'Acerto a favor' },
  { value: 'debit', label: 'Acerto contra' },
]

/** Pagamento ou acerto na conta de alguém. */
export function EntryDrawer({ club, regularIds, initial, onClose }: { club: ClubDetails; regularIds: string[]; initial: { personId: string | null; amount: number | null }; onClose: () => void }) {
  const { run, pending } = useAction()
  const [form, setForm] = useState({ personId: initial.personId, amount: initial.amount, kind: 'payment', date: new Date() as Date | null, note: '' })
  const set = (change: Partial<typeof form>) => setForm({ ...form, ...change })
  const account = useGet<Statement>(form.personId && `/api/clubs/${club.id}/finance/people/${form.personId}`).data
  const people = new Map(club.members.map(({ person }) => [person.id, person]))
  // Quem saiu do clube ainda pode ter conta.
  if (account) people.set(account.person.id, account.person)
  const isPayment = form.kind === 'payment'

  return (
    <FormDrawer
      title={isPayment ? 'Registrar pagamento' : 'Registrar acerto'} submitLabel="Registrar" pending={pending} onClose={onClose}
      disabled={!form.personId || !form.amount || !form.date || (!isPayment && !form.note.trim())}
      onSubmit={() => void run(() => api.post(`/api/clubs/${club.id}/finance/entries`, {
        personId: form.personId, kind: isPayment ? 'Payment' : 'Adjustment', amount: form.kind === 'debit' ? -form.amount! : form.amount,
        date: toIsoDate(form.date!), note: form.note.trim() || null,
      }), isPayment ? 'Pagamento registrado.' : 'Acerto registrado.').then((ok) => ok && onClose())}
    >
      <ToggleGroup label="Tipo de lançamento" size="small" fullWidth options={ENTRY_KINDS} value={form.kind} onChange={(kind) => kind && set({ kind })} />
      <Select
        label="Pessoa" required searchable value={form.personId} onChange={(personId) => set({ personId })} noOptionsText="Ninguém com esse nome"
        options={peopleOptions(people.values(), regularIds)}
        helperText={account && `Saldo de hoje: ${formatMoney(account.balance)}`}
      />
      <NumberField label="Valor" required {...money} value={form.amount} onChange={(amount) => set({ amount })} />
      <DatePicker label="Dia" required value={form.date} onChange={(date) => set({ date })} />
      <TextField label={isPayment ? 'Anotação (opcional)' : 'Motivo'} required={!isPayment} value={form.note} onChange={(note) => set({ note })} maxLength={200} />
    </FormDrawer>
  )
}

/** Jogos que um avulso deve e que não vieram das listas do sistema. */
export function GuestGamesDrawer({ club, data, onClose }: { club: ClubDetails; data: ClubFinance; onClose: () => void }) {
  const { run, pending } = useAction()
  const [personId, setPersonId] = useState<string | null>(null)
  const [days, setDays] = useState<string[]>([])
  const [day, setDay] = useState<Date | null>(null)
  const [amount, setAmount] = useState(data.championships.find((c) => c.billing)?.billing?.guestPrice ?? null)
  const [note, setNote] = useState('')
  // O dia que está no campo já conta, para ninguém esquecer de adicionar o último.
  const dates = [...new Set([...days, ...(day ? [toIsoDate(day)] : [])])].sort()

  return (
    <FormDrawer
      title="Adicionar avulso" submitLabel="Adicionar" pending={pending} disabled={!personId || dates.length === 0 || !amount} onClose={onClose}
      onSubmit={() => void run(() => api.post(`/api/clubs/${club.id}/finance/guest-games`, { personId, dates, amount, note: note.trim() || null }), 'Avulso adicionado.').then((ok) => ok && onClose())}
    >
      <Select
        label="Quem jogou" required searchable value={personId} onChange={setPersonId} noOptionsText="Ninguém com esse nome"
        options={peopleOptions(club.members.map((m) => m.person), data.regularIds)}
      />
      <GuestField clubId={club.id} onCreated={setPersonId} />
      <Stack direction="row" sx={{ gap: 1, alignItems: 'flex-start' }}>
        <Box sx={{ flex: 1 }}><DatePicker label="Dia que jogou" required={days.length === 0} disableFuture value={day} onChange={setDay} /></Box>
        <Box sx={{ mt: 1, flexShrink: 0 }}><Button variant="outlined" disabled={!day} onClick={() => { setDays(dates); setDay(null) }}>Mais um dia</Button></Box>
      </Stack>
      {days.length > 0 && (
        <Stack direction="row" role="group" aria-label="Dias adicionados" sx={{ gap: 1, flexWrap: 'wrap' }}>
          {days.map((iso) => <Chip key={iso} label={formatDate(iso)} deleteLabel={`Tirar o dia ${formatDate(iso)}`} onDelete={() => setDays(days.filter((d) => d !== iso))} />)}
        </Stack>
      )}
      <NumberField label="Valor por jogo" required {...money} value={amount} onChange={setAmount} />
      <TextField label="Anotação (opcional)" value={note} onChange={setNote} maxLength={200} />
      {dates.length > 0 && amount ? <Typography fontWeight={700}>Vai dever {formatMoney(dates.length * amount)} ({dates.length} {dates.length === 1 ? 'jogo' : 'jogos'})</Typography> : null}
    </FormDrawer>
  )
}

/** Quem paga um jogo que já passou. O que for diferente da regra fica marcado como ajuste. */
export function GameChargesDrawer({ gameDayId, onClose }: { gameDayId: string; onClose: () => void }) {
  const query = useGet<GameCharges>(`/api/game-days/${gameDayId}/charges`)
  const { run, pending } = useAction()
  const [changes, setChanges] = useState<Record<string, boolean>>({})
  const people = query.data?.people ?? []
  const isCharged = (item: GameCharges['people'][number]) => changes[item.person.id] ?? item.isCharged
  const markAll = (next: (item: GameCharges['people'][number]) => boolean) => setChanges(Object.fromEntries(people.map((item) => [item.person.id, next(item)])))
  const save = (charges: { personId: string; isCharged: boolean }[], message: string) =>
    void run(() => api.put(`/api/game-days/${gameDayId}/charges`, { charges }), message).then((ok) => ok && onClose())

  return (
    <FormDrawer
      title={query.data ? `Quem paga o jogo de ${formatDate(query.data.date)}` : 'Quem paga o jogo'} submitLabel="Salvar" pending={pending} disabled={!query.data} onClose={onClose}
      onSubmit={() => save(people.map((item) => ({ personId: item.person.id, isCharged: isCharged(item) })), 'Cobrança do jogo salva.')}
    >
      <Async query={query}>
        {(game) => (
          <>
            {game.status === 'Cancelled' && <Typography>Este jogo foi cancelado. Ninguém paga, a não ser que você marque.</Typography>}
            <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>
              <Button size="small" variant="outlined" onClick={() => markAll((item) => item.isRegular || isCharged(item))}>Cobrar todos os mensalistas</Button>
              <Button size="small" variant="outlined" onClick={() => markAll(() => false)}>Não cobrar ninguém</Button>
              {game.people.some((p) => p.isManual) && <Button size="small" variant="text" disabled={pending} onClick={() => save([], 'O jogo voltou à regra automática.')}>Voltar ao automático</Button>}
            </Stack>
            {[true, false].map((isRegular) => {
              const group = game.people.filter((p) => p.isRegular === isRegular)
              if (group.length === 0) return null
              return (
                <Box key={String(isRegular)} component="fieldset" sx={{ border: 0, m: 0, p: 0 }}>
                  <Box component="legend" sx={{ p: 0, fontWeight: 700 }}>{isRegular ? 'Mensalistas' : 'Avulsos'} ({formatMoney(group[0].price)})</Box>
                  <Stack>
                    {group.map((item) => (
                      <Checkbox
                        key={item.person.id} checked={isCharged(item)} onChange={(checked) => setChanges({ ...changes, [item.person.id]: checked })}
                        label={[item.person.name, item.isLate && 'saiu fora do prazo', item.isManual && 'ajustado'].filter(Boolean).join(' · ')}
                      />
                    ))}
                  </Stack>
                </Box>
              )
            })}
          </>
        )}
      </Async>
    </FormDrawer>
  )
}
