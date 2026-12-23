import Box from '@mui/material/Box'
import { Button, Chip, NumberField, RadioGroup, Select, Typography } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { BetMarket, BetMarketStatus, ClubBets } from '../../api/types'
import { Async } from '../../components/Async'
import { Row, Rows, Section } from '../../components/Section'
import { FormDrawer } from '../../components/SideDrawer'
import type { ClubTabProps } from './ClubPage'

const points = (value: number) => `${value.toLocaleString('pt-BR')} ${value === 1 ? 'ponto' : 'pontos'}`

const statusChip: Record<BetMarketStatus, { label: string; color: 'success' | 'info' | 'neutral' }> = {
  Open: { label: 'Apostas abertas', color: 'success' },
  Closed: { label: 'Esperando o resultado', color: 'info' },
  Settled: { label: 'Encerrada', color: 'neutral' },
  Refunded: { label: 'Pontos devolvidos', color: 'neutral' },
}

const urlOf = (clubId: string, market: BetMarket) => `/api/clubs/${clubId}/bets/${market.kind === 'Friendly' ? 'friendlies' : 'seasons'}/${market.id}`

/** Apostas do clube em pontos fictícios: nos amistosos e em quem termina a temporada em 1º. */
export function BetsTab({ club }: ClubTabProps) {
  const bets = useGet<ClubBets>(`/api/clubs/${club.id}/bets`)
  const [betting, setBetting] = useState<BetMarket | null>(null)

  return (
    <Async query={bets}>
      {(data) => (
        <>
          <Section
            title="Bets" icon="wallet"
            description={`Cada membro começa com ${points(1000)}, só de brincadeira. Quem acerta divide o bolo na proporção do que apostou; se ninguém acertar, os pontos voltam.`}
            actions={<Chip label={`Seus pontos: ${data.available.toLocaleString('pt-BR')}`} color="success" />}
          >
            {data.markets.length === 0
              ? <EmptyState icon={<TemplateIcon name="wallet" size="inherit" />} message="Nenhuma aposta aberta" description="As apostas abrem quando há um amistoso marcado ou uma temporada que ainda não começou." />
              : (
                <Rows label="Apostas" min={640}>
                  {data.markets.map((market) => {
                    const picked = market.mine && market.options.find((o) => o.key === market.mine!.pick)
                    const winners = market.options.filter((o) => market.winningKeys.includes(o.key)).map((o) => o.label)
                    return (
                      <Row
                        key={market.id}
                        end={market.status === 'Open' && (
                          <Button size="small" variant={market.mine ? 'outlined' : 'contained'} aria-haspopup="dialog" aria-label={`${market.mine ? 'Mudar a aposta' : 'Apostar'}: ${market.title}`} onClick={() => setBetting(market)}>
                            {market.mine ? 'Mudar aposta' : 'Apostar'}
                          </Button>
                        )}
                      >
                        <Box sx={{ minWidth: 0 }}>
                          <Typography fontWeight={600}>{market.title}</Typography>
                          <Typography fontSize={14} textColor="text.secondary">{[market.subtitle, `Bolo: ${points(market.pool)}`].join(' · ')}</Typography>
                          {winners.length > 0 && <Typography fontSize={14}>Resultado: {winners.join(', ')}</Typography>}
                          <Box sx={{ mt: 0.5, display: 'flex', gap: 1, flexWrap: 'wrap' }}>
                            <Chip label={statusChip[market.status].label} color={statusChip[market.status].color} />
                            {market.mine && picked && <Chip label={`Sua aposta: ${points(market.mine.amount)} em ${picked.label}`} color="info" />}
                            {market.mine?.payout != null && <Chip label={`Você recebeu ${points(market.mine.payout)}`} color={market.mine.payout > market.mine.amount ? 'success' : 'neutral'} />}
                          </Box>
                        </Box>
                      </Row>
                    )
                  })}
                </Rows>
              )}
          </Section>

          <Section title="Ranking dos apostadores" icon="trophy" description="Pontos de cada membro agora, com as apostas em aberto descontadas.">
            <Rows label="Ranking dos apostadores" min={400}>
              {data.bettors.map((bettor, index) => (
                <Row key={bettor.person.id} person={bettor.person} end={<Typography fontWeight={700}>{points(bettor.balance)}</Typography>}>
                  <Box sx={{ minWidth: 0 }}>
                    <Typography fontWeight={600}>{index + 1}º {bettor.person.name}</Typography>
                    <Typography fontSize={14} textColor="text.secondary">{bettor.hits === 1 ? '1 acerto' : `${bettor.hits} acertos`}</Typography>
                  </Box>
                </Row>
              ))}
            </Rows>
          </Section>

          {betting && <BetForm clubId={club.id} market={betting} available={data.available} onClose={() => setBetting(null)} />}
        </>
      )}
    </Async>
  )
}

/** Faz, muda ou tira a aposta numa disputa aberta. */
function BetForm({ clubId, market, available, onClose }: { clubId: string; market: BetMarket; available: number; onClose: () => void }) {
  const { run, pending } = useAction()
  const [pick, setPick] = useState<string | null>(market.mine?.pick ?? null)
  const [amount, setAmount] = useState<number | null>(market.mine?.amount ?? null)
  // A aposta atual volta para o saldo quando é trocada.
  const max = available + (market.mine?.amount ?? 0)
  const options = market.options.map((o) => ({ value: o.key, label: o.stake > 0 ? `${o.label} (${points(o.stake)} apostados)` : o.label }))
  const url = urlOf(clubId, market)

  return (
    <FormDrawer
      title={market.title} submitLabel={market.mine ? 'Salvar aposta' : 'Apostar'} pending={pending} disabled={!pick || !amount || amount > max} onClose={onClose}
      onSubmit={() => void run(() => api.put(url, { pick, amount }), 'Aposta feita. Boa sorte!').then((ok) => ok && onClose())}
    >
      <Typography textColor="text.secondary">{market.subtitle}</Typography>
      {market.kind === 'Friendly'
        ? <RadioGroup label="Seu palpite" value={pick ?? ''} onChange={setPick} options={options} />
        : <Select label="Quem termina em 1º" required searchable value={pick} onChange={setPick} options={options} noOptionsText="Ninguém com esse nome" />}
      <NumberField label="Pontos" required min={1} max={max} value={amount} onChange={setAmount} helperText={`Você pode apostar até ${points(max)}.`} />
      {market.mine && (
        <Box>
          <Button variant="text" disabled={pending} onClick={() => void run(() => api.delete(url), 'Aposta retirada. Os pontos voltaram.').then((ok) => ok && onClose())}>Retirar minha aposta</Button>
        </Box>
      )}
    </FormDrawer>
  )
}
