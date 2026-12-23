import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Avatar, Button, ButtonBase, Select, Table, Typography } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { useGet } from '../../api/client'
import type { ClubDetails, ClubFinance, MonthSheet, SheetRow } from '../../api/types'
import { Async } from '../../components/Async'
import { CopyText } from '../../components/CopyText'
import { PersonCard, ItemCards } from '../../components/ItemCard'
import { MonthNav } from '../../components/MonthNav'
import { Section } from '../../components/Section'
import { formatDate, formatDay, formatMoney, formatMonth, toIsoDate } from '../../lib/format'
import { Balance } from './Balance'
import type { ClubTabProps } from './ClubPage'
import { BillingDrawer, EntryDrawer, GameChargesDrawer, GuestGamesDrawer, OpeningsDrawer } from './FinanceDrawers'
import { DEBT } from './moneyColors'
import { SplitCard } from './SplitCard'
import { SplitDrawer, SplitForm } from './SplitDrawers'
import { StatementDrawer } from './StatementDrawer'

type OpenDrawer =
  | { kind: 'billing' | 'openings' | 'newSplit' | 'guest' }
  | { kind: 'entry'; personId: string | null; amount: number | null }
  | { kind: 'statement'; personId: string; month?: string }
  | { kind: 'game'; gameDayId: string }
  | { kind: 'split'; id: string }

const financeUrl = (clubId: string, championshipId?: string, month?: string) => {
  const search = new URLSearchParams({ ...(championshipId && { championshipId }), ...(month && { month }) }).toString()
  return `/api/clubs/${clubId}/finance${search && `?${search}`}`
}

/** Pagamentos: o mês dos mensalistas, o que os avulsos devem e os rateios. O membro vê só o que é dele. */
export function FinanceTab({ club }: ClubTabProps) {
  const query = useGet<ClubFinance>(financeUrl(club.id))
  const [drawer, setDrawer] = useState<OpenDrawer | null>(null)
  const close = () => setDrawer(null)

  return (
    <Async query={query}>
      {(data) => {
        const { canManage } = data
        const openStatement = (personId: string) => setDrawer({ kind: 'statement', personId })
        const split = drawer?.kind === 'split' ? data.splits.find((s) => s.id === drawer.id) : undefined
        return (
          <>
            {!canManage && <MyBalance club={club} data={data} onOpen={openStatement} />}
            <SheetSection club={club} data={data} onOpen={setDrawer} />
            {canManage && <GuestsSection data={data} onOpen={setDrawer} />}
            <SplitsSection data={data} onOpen={setDrawer} />

            {drawer?.kind === 'billing' && <BillingDrawer championships={data.championships} onClose={close} />}
            {drawer?.kind === 'guest' && <GuestGamesDrawer club={club} data={data} onClose={close} />}
            {drawer?.kind === 'openings' && <OpeningsDrawer club={club} openings={data.openings} onClose={close} />}
            {drawer?.kind === 'entry' && <EntryDrawer club={club} regularIds={data.regularIds} initial={drawer} onClose={close} />}
            {drawer?.kind === 'statement' && (
              <StatementDrawer
                clubId={club.id} personId={drawer.personId} canManage={canManage} onClose={close}
                initialMonth={drawer.month ?? data.sheet?.month ?? toIsoDate(new Date()).slice(0, 7)}
                onPay={(amount) => setDrawer({ kind: 'entry', personId: drawer.personId, amount })}
              />
            )}
            {drawer?.kind === 'game' && <GameChargesDrawer gameDayId={drawer.gameDayId} onClose={close} />}
            {drawer?.kind === 'newSplit' && <SplitForm club={club} regularIds={data.regularIds} onClose={close} />}
            {split && <SplitDrawer club={club} regularIds={data.regularIds} split={split} onClose={close} />}
          </>
        )
      }}
    </Async>
  )
}

function MyBalance({ club, data, onOpen }: { club: ClubDetails; data: ClubFinance; onOpen: (personId: string) => void }) {
  const me = useGet<{ personId: string | null }>('/api/me').data
  const { myBalance } = data
  const mine = data.guests.find((g) => g.person.id === me?.personId)
  return (
    <Section
      title="Meu saldo" icon="wallet" description={`Sua conta em ${club.profile.name}. Só você e a diretoria veem.`}
      actions={me?.personId && <Button variant="outlined" aria-haspopup="dialog" onClick={() => onOpen(me.personId!)}>Ver extrato</Button>}
    >
      <Balance value={myBalance} fontSize={32} />
      <Typography textColor="text.secondary">
        {myBalance < 0 ? 'Você está devendo.' : myBalance > 0 ? 'Você tem saldo para os próximos jogos.' : 'Está tudo em dia.'}
        {mine && mine.openGames.length > 0 && ` Jogos em aberto: ${mine.openGames.map(formatDay).join(', ')}.`}
      </Typography>
    </Section>
  )
}

function SheetSection({ club, data, onOpen }: { club: ClubDetails; data: ClubFinance; onOpen: (drawer: OpenDrawer) => void }) {
  const [championshipId, setChampionshipId] = useState<string>()
  const [month, setMonth] = useState<string>()
  const query = useGet<ClubFinance>(financeUrl(club.id, championshipId, month))
  const { canManage } = data
  const hasBilling = data.championships.some((c) => c.billing)
  // O mês de hoje vem da API, que usa o horário de Brasília.
  const current = data.sheet?.month
  const shown = month ?? current

  if (!hasBilling && !canManage) return null
  return (
    <Section
      title="Mensalistas" icon="$"
      description={club.contact.pixKey
        ? <>Pix para pagamento: <CopyText name="Pix" value={club.contact.pixKey} fontSize={14} /></>
        : canManage ? 'Nenhum Pix cadastrado. Informe a chave em "Editar clube".' : 'Seus jogos do mês.'}
      actions={canManage && (
        <>
          <Button variant="outlined" aria-haspopup="dialog" disabled={data.championships.length === 0} onClick={() => onOpen({ kind: 'billing' })}>Valores e regras</Button>
          <Button variant="outlined" aria-haspopup="dialog" onClick={() => onOpen({ kind: 'openings' })}>Saldos iniciais</Button>
          <Button aria-haspopup="dialog" onClick={() => onOpen({ kind: 'entry', personId: null, amount: null })}>Registrar pagamento</Button>
        </>
      )}
    >
      {!hasBilling || !shown ? (
        <EmptyState
          icon={<TemplateIcon name="wallet" size="inherit" />} message="A cobrança ainda não foi ligada"
          description={data.championships.length ? 'Em "Valores e regras", diga quanto custa o jogo e a partir de quando cobrar. Depois, lance os saldos de hoje em "Saldos iniciais".' : 'Crie um campeonato individual no clube para cobrar os jogos dele.'}
        />
      ) : (
        <>
          <Stack direction="row" sx={{ mb: 2, gap: 2, flexWrap: 'wrap', alignItems: 'center' }}>
            {data.championships.length > 1 && (
              <Box sx={{ flex: '1 1 240px', maxWidth: 420 }}>
                <Select
                  label="Campeonato" value={championshipId ?? data.championshipId} onChange={(value) => setChampionshipId(value === data.championshipId ? undefined : value ?? undefined)}
                  options={data.championships.map((c) => ({ value: c.id, label: c.name }))}
                />
              </Box>
            )}
            <MonthNav month={shown} onChange={(next) => setMonth(next === current ? undefined : next)} />
          </Stack>
          <Async query={query}>
            {({ sheet }) => sheet
              ? <SheetTable sheet={sheet} canManage={canManage} showDue={shown >= current!} onOpen={onOpen} />
              : <EmptyState icon={<TemplateIcon name="wallet" size="inherit" />} message="A cobrança deste campeonato ainda não foi ligada" />}
          </Async>
        </>
      )}
    </Section>
  )
}

function SheetTable({ sheet, canManage, showDue, onOpen }: { sheet: MonthSheet; canManage: boolean; showDue: boolean; onOpen: (drawer: OpenDrawer) => void }) {
  const sum = (pick: (row: SheetRow) => number) => formatMoney(sheet.rows.reduce((total, row) => total + pick(row), 0))
  const has = (pick: (row: SheetRow) => number) => sheet.rows.some((row) => pick(row) !== 0)
  if (sheet.rows.length === 0) {
    return <EmptyState icon={<TemplateIcon name="groups" size="inherit" />} message={canManage ? 'Nenhum mensalista no elenco' : 'Você não é mensalista neste campeonato'} />
  }

  const money = (id: string, header: string, pick: (row: SheetRow) => number) =>
    ({ id, header, render: (row: SheetRow) => formatMoney(pick(row)), footer: canManage ? sum(pick) : undefined })
  return (
    <>
      {/* O `align` da coluna do Tessera perde para o padrão quando outra tabela já foi aberta; aqui ele tem mais prioridade. */}
      <Box sx={{ '& tr > * + *': { textAlign: 'right', whiteSpace: 'nowrap' } }}>
        <Table
          caption={`Mensalistas em ${formatMonth(sheet.month)}`} rows={sheet.rows} getRowId={(row) => row.person.id}
          columns={[
            {
              id: 'name', header: 'Atleta', rowHeader: true, sticky: 'left', minWidth: 150, footer: canManage ? 'Total' : undefined,
              render: ({ person }) => (
                <ButtonBase aria-haspopup="dialog" textAlign="start" onClick={() => onOpen({ kind: 'statement', personId: person.id, month: sheet.month })}>
                  <Stack direction="row" component="span" sx={{ gap: 1, alignItems: 'center' }}>
                    <Avatar name={person.name} src={person.photoUrl ?? undefined} size={32} fontSize={12} decorative />
                    <Typography component="span" fontWeight={600}>{person.name}</Typography>
                  </Stack>
                </ButtonBase>
              ),
            },
            money('opening', 'Saldo anterior', (row) => row.opening),
            money('paid', 'Pago', (row) => row.paid),
            ...(has((row) => row.adjustments) ? [money('adjustments', 'Acertos', (row) => row.adjustments)] : []),
            ...sheet.games.map((game) => ({
              id: game.id,
              header: isDone(game.status) && canManage
                ? <ButtonBase aria-haspopup="dialog" aria-label={`Quem paga o jogo de ${formatDate(game.date)}`} onClick={() => onOpen({ kind: 'game', gameDayId: game.id })}><span style={{ textDecoration: 'underline' }}>{formatDay(game.date)}</span></ButtonBase>
                : formatDay(game.date),
              render: (row: SheetRow) => <Charge charge={row.charges.find((c) => c.gameDayId === game.id)} />,
              footer: canManage ? !isDone(game.status) ? '–' : sum((row) => row.charges.find((c) => c.gameDayId === game.id)?.amount ?? 0) : undefined,
            })),
            ...(has((row) => row.otherGames) ? [money('other', 'Outros campeonatos', (row) => row.otherGames)] : []),
            { id: 'closing', header: 'Saldo', render: (row) => <Balance value={row.closing} fontSize={14} />, footer: canManage ? sum((row) => row.closing) : undefined },
            ...(showDue ? [money('due', 'Falta pagar', (row) => row.due)] : []),
          ]}
        />
      </Box>
      <Box sx={{ mt: 1.5 }}>
        <Typography fontSize={13} textColor="text.secondary">
          {canManage && 'Quem joga paga. Quem sai da lista fora do prazo também. Clique no nome para ver o extrato ou no dia para mudar quem paga. '}
          {showDue && sheet.upcomingGames > 0 && `Falta pagar já conta ${sheet.upcomingGames === 1 ? 'o jogo que ainda vem' : `os ${sheet.upcomingGames} jogos que ainda vêm`} neste mês. `}
          "Fora do prazo" é quem saiu da lista tarde e paga. "Ajustado" é o que a diretoria mudou à mão. "–" é jogo que ainda não aconteceu.
        </Typography>
      </Box>
    </>
  )
}

const isDone = (status: MonthSheet['games'][number]['status']) => status === 'Finished' || status === 'Cancelled'

function Charge({ charge }: { charge?: SheetRow['charges'][number] }) {
  if (!charge) return '–'
  const isLate = charge.isLate && charge.amount > 0
  const note = [isLate && 'fora do prazo', charge.isManual && 'ajustado'].filter(Boolean).join(', ')
  return (
    <Typography component="span" fontSize={14} textColor={isLate ? DEBT : charge.amount === 0 ? 'text.secondary' : undefined} fontWeight={isLate ? 700 : undefined}>
      {formatMoney(charge.amount)}
      {note && <><br /><Typography component="span" fontSize={12} textColor={isLate ? DEBT : 'text.secondary'}>{note}</Typography></>}
    </Typography>
  )
}

function GuestsSection({ data, onOpen }: { data: ClubFinance; onOpen: (drawer: OpenDrawer) => void }) {
  const owed = data.guests.reduce((total, guest) => total + Math.max(0, -guest.balance), 0)
  return (
    <Section
      title="Avulsos" icon="groups"
      actions={<Button aria-haspopup="dialog" onClick={() => onOpen({ kind: 'guest' })}>Adicionar avulso</Button>}
      description={owed > 0 ? `Os dias que cada um jogou e ainda não pagou. Total a receber: ${formatMoney(owed)}.` : 'Os dias que cada um jogou e ainda não pagou.'}
    >
      {data.guests.length === 0
        ? <EmptyState icon={<TemplateIcon name="check" size="inherit" />} message="Nenhum avulso devendo" description='Quem joga de avulso aparece aqui sozinho. Para anotar alguém à mão, use "Adicionar avulso".' />
        : (
          <ItemCards label="Avulsos" min={360}>
            {data.guests.map(({ person, balance, openGames, older }) => (
              <PersonCard
                key={person.id} person={person} onOpen={() => onOpen({ kind: 'statement', personId: person.id })}
                detail={balance > 0 ? 'Tem saldo a favor' : [
                  openGames.length > 0 && `${openGames.length} ${openGames.length === 1 ? 'jogo' : 'jogos'}: ${openGames.map(formatDay).join(', ')}`,
                  older > 0 && `${formatMoney(older)} de antes`,
                ].filter(Boolean).join(' · ')}
                end={(
                  <>
                    <Balance value={balance} />
                    {balance < 0 && <Button size="small" variant="outlined" aria-haspopup="dialog" aria-label={`Registrar pagamento de ${person.name}`} onClick={() => onOpen({ kind: 'entry', personId: person.id, amount: -balance })}>Pagou</Button>}
                  </>
                )}
              />
            ))}
          </ItemCards>
        )}
    </Section>
  )
}

function SplitsSection({ data, onOpen }: { data: ClubFinance; onOpen: (drawer: OpenDrawer) => void }) {
  const { canManage, splits } = data
  if (!canManage && splits.length === 0) return null
  return (
    <Section
      title="Rateios" icon="cart" description="Despesas divididas, como um churrasco. Ficam separadas do saldo dos jogos."
      actions={canManage && <Button aria-haspopup="dialog" onClick={() => onOpen({ kind: 'newSplit' })}>Novo rateio</Button>}
    >
      {splits.length === 0
        ? <EmptyState icon={<TemplateIcon name="cart" size="inherit" />} message="Nenhum rateio" />
        : <Stack component="ul" aria-label="Rateios" sx={{ listStyle: 'none', m: 0, p: 0, gap: 2 }}>{splits.map((split) => <SplitCard key={split.id} split={split} canManage={canManage} onOpen={() => onOpen({ kind: 'split', id: split.id })} />)}</Stack>}
    </Section>
  )
}
