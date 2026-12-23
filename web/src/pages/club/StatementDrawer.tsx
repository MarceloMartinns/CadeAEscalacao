import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Accordion, Avatar, Button, IconButton, Typography } from '@tessera-ts/assets'
import { DateBadge, TemplateIcon } from '@tessera-ts/templates'
import { useState, type ReactNode } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { Statement } from '../../api/types'
import { Async } from '../../components/Async'
import { MonthNav } from '../../components/MonthNav'
import { FormDrawer, SideDrawer } from '../../components/SideDrawer'
import { formatDate, formatMoney, formatMonth, shortDate } from '../../lib/format'
import { useBrand } from '../../theme/brand'
import { Balance } from './Balance'
import { CREDIT, DEBT } from './moneyColors'

type Line = Statement['lines'][number]
type Game = Statement['games'][number]

interface StatementDrawerProps {
  clubId: string
  personId: string
  /** Mês em que o painel abre, no formato "2026-12". */
  initialMonth: string
  canManage: boolean
  onPay: (amount: number | null) => void
  onClose: () => void
}

/** Conta de uma pessoa: o saldo de hoje e, um mês por vez, os jogos e o que entrou e saiu. */
export function StatementDrawer({ clubId, personId, initialMonth, canManage, onPay, onClose }: StatementDrawerProps) {
  const query = useGet<Statement>(`/api/clubs/${clubId}/finance/people/${personId}`)
  const { surface } = useBrand()
  const { run, pending } = useAction()
  const [month, setMonth] = useState(initialMonth)
  const [removing, setRemoving] = useState<Line | null>(null)

  if (removing) {
    return (
      <FormDrawer
        title="Apagar lançamento" submitLabel="Apagar" danger pending={pending} onClose={() => setRemoving(null)}
        onSubmit={() => void run(() => api.delete(`/api/ledger/${removing.entryId}`), 'Lançamento apagado.').then((ok) => ok && setRemoving(null))}
      >
        <Typography>{removing.description} de {formatMoney(removing.amount)}, do dia {formatDate(removing.date)}, vai sair da conta. Não dá para desfazer.</Typography>
      </FormDrawer>
    )
  }

  const balance = query.data?.balance ?? 0
  return (
    <SideDrawer
      title={query.data ? `Extrato: ${query.data.person.name}` : 'Extrato'} onClose={onClose}
      footer={(
        <>
          <Button variant="text" onClick={onClose}>Fechar</Button>
          {canManage && <Button onClick={() => onPay(balance < 0 ? -balance : null)}>Registrar pagamento</Button>}
        </>
      )}
    >
      <Async query={query}>
        {({ person, lines, games }) => {
          const monthGames = games.filter((game) => game.date.startsWith(month))
          const monthLines = lines.filter((line) => line.date.startsWith(month))
          const name = formatMonth(month)
          return (
            <>
              <Stack direction="row" sx={{ gap: 2, alignItems: 'center' }}>
                <Avatar name={person.name} src={person.photoUrl ?? undefined} size={56} decorative />
                <Box>
                  <Typography fontSize={14} textColor="text.secondary">Saldo de hoje</Typography>
                  <Balance value={balance} fontSize={24} />
                </Box>
              </Stack>
              <Stack sx={{ mt: 1, py: 0.5, alignItems: 'center', bgcolor: surface.soft, border: '1px solid', borderColor: surface.line, borderRadius: '12px' }}>
                <MonthNav month={month} onChange={setMonth} />
              </Stack>
              <Accordion
                multiple variant="plain" headingLevel={4} fontSize={17} fontWeight={700} borderColor={surface.line} defaultExpanded={['games', 'lines']}
                items={[
                  {
                    id: 'games', title: <Counted title="Jogos jogados" count={monthGames.length} />,
                    content: monthGames.length === 0 ? <Empty>Nenhum jogo em {name}.</Empty> : (
                      <DatedList label={`Jogos de ${name}`}>
                        {monthGames.map((game) => (
                          <DatedItem key={game.id} date={game.date} title={game.championship}>
                            <Result game={game} />
                          </DatedItem>
                        ))}
                      </DatedList>
                    ),
                  },
                  {
                    id: 'lines', title: <Counted title="Pagamentos e cobranças" count={monthLines.length} />,
                    content: monthLines.length === 0 ? <Empty>Nada lançado em {name}.</Empty> : (
                      <DatedList label={`Lançamentos de ${name}`}>
                        {monthLines.map((line, index) => (
                          <DatedItem key={line.entryId ?? `${line.date}-${index}`} date={line.date} title={line.description} note={line.note}>
                            <Box sx={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                              <Typography fontWeight={700} textColor={line.amount > 0 ? CREDIT : undefined}>{line.amount > 0 && '+'}{formatMoney(line.amount)}</Typography>
                              <Typography fontSize={12} textColor="text.secondary">Saldo {formatMoney(line.balance)}</Typography>
                            </Box>
                            {canManage && line.entryId && (
                              <IconButton size="small" iconColor="error.main" icon={<TemplateIcon name="delete" size="inherit" />} label={`Apagar ${line.description.toLowerCase()} de ${formatDate(line.date)}`} onClick={() => setRemoving(line)} />
                            )}
                          </DatedItem>
                        ))}
                      </DatedList>
                    ),
                  },
                ]}
              />
            </>
          )
        }}
      </Async>
    </SideDrawer>
  )
}

/** Título com a quantidade numa bolinha. */
function Counted({ title, count }: { title: string; count: number }) {
  const { main } = useBrand()
  return (
    <>
      {title}{' '}
      <Box component="span" sx={{ ml: 0.5, px: 0.75, boxSizing: 'border-box', minWidth: 24, height: 24, display: 'inline-flex', alignItems: 'center', justifyContent: 'center', borderRadius: '12px', bgcolor: main, color: '#FFFFFF', fontSize: 13 }}>{count}</Box>
    </>
  )
}

const Empty = ({ children }: { children: ReactNode }) => <Typography textColor="text.secondary">{children}</Typography>

function DatedList({ label, children }: { label: string; children: ReactNode }) {
  return <Stack component="ul" aria-label={label} sx={{ listStyle: 'none', m: 0, p: 0, pt: 0.5, pb: 1, gap: 2.5 }}>{children}</Stack>
}

/** O dia numa caixinha, o que aconteceu ao lado e o valor ou placar à direita. */
function DatedItem({ date, title, note, children }: { date: string; title: string; note?: string | null; children: ReactNode }) {
  const { soft } = useBrand()
  const { day, weekday } = shortDate(date)
  return (
    <Stack component="li" direction="row" sx={{ gap: 1.5, alignItems: 'center' }}>
      <DateBadge day={day} time={weekday} width={60} borderRadius={8} backgroundColor={soft} />
      <Box sx={{ flex: 1, minWidth: 0, overflowWrap: 'anywhere' }}>
        <Typography fontWeight={600}>{title}</Typography>
        {note && <Typography fontSize={13} textColor="text.secondary">{note}</Typography>}
      </Box>
      <Stack direction="row" sx={{ gap: 1, alignItems: 'center', flexShrink: 0 }}>{children}</Stack>
    </Stack>
  )
}

/** Resultado do lado da pessoa. Jogo importado pode ter só o saldo. */
function Result({ game: { score, against, difference } }: { game: Game }) {
  const outcome = difference > 0 ? 'Venceu' : difference < 0 ? 'Perdeu' : 'Empatou'
  const detail = score !== null && against !== null ? `${score} x ${against}` : difference !== 0 ? `por ${Math.abs(difference)}` : null
  return (
    <Box sx={{ textAlign: 'right' }}>
      <Typography fontSize={14} fontWeight={700} textColor={difference > 0 ? CREDIT : difference < 0 ? DEBT : undefined}>{outcome}</Typography>
      {detail && <Typography fontSize={13} textColor="text.secondary">{detail}</Typography>}
    </Box>
  )
}
