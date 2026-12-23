import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Card, Chart, Chip, Link, Progress, Typography, type ChartSeries } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useGet } from '../../api/client'
import type { Award, ChampionshipAwards, GameAwards } from '../../api/types'
import { Async } from '../../components/Async'
import { CardGrid, Section } from '../../components/Section'
import { formatDate } from '../../lib/format'
import { useBrand } from '../../theme/brand'
import { awardColor, otherColor, seriesColors } from '../../theme/tessera'
import type { ChampionshipTabProps } from './ChampionshipPage'
import { useSeasonFilter } from './useSeasonFilter'

type AwardKind = 'best' | 'worst'
interface Tally { id: string; name: string; count: number }

const MONTHS = ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez']
const MAX_RANKED = 8
/** Primeiros de cada gráfico por mês que ganham cor própria. Somando os dois, não passam das cores disponíveis. */
const MAX_COLORED = seriesColors.length / 2
const titles = { best: 'Craques', worst: 'Perebas' } as const

const times = (count: number) => `${count} ${count === 1 ? 'vez' : 'vezes'}`
const namesOf = (award: Award) => award.people.map((person) => person?.name ?? 'Goleiro de aluguel').join(' e ')

/** Quantas vezes cada pessoa foi eleita. No empate, conta para todos os empatados. */
function tally(games: GameAwards[], kind: AwardKind): Tally[] {
  const byPerson = new Map<string, Tally>()
  for (const person of games.flatMap((game) => game[kind].people)) {
    if (!person) continue
    const entry = byPerson.get(person.id) ?? { id: person.id, name: person.name, count: 0 }
    byPerson.set(person.id, { ...entry, count: entry.count + 1 })
  }
  return [...byPerson.values()].sort((a, b) => b.count - a.count || a.name.localeCompare(b.name))
}

/**
 * Meses do primeiro ao último jogo, em ordem, como `2026-03`. Uma temporada pode virar o ano:
 * aí o rótulo leva o ano junto (`dez/26`, `jan/27`).
 */
export function monthsOf(games: GameAwards[]) {
  if (games.length === 0) return []
  const dates = games.map((game) => game.date).sort()
  const [first, last] = [dates[0], dates[dates.length - 1]]
  const keys: string[] = []
  for (let [year, month] = [Number(first.slice(0, 4)), Number(first.slice(5, 7))]; `${year}-${String(month).padStart(2, '0')}` <= last.slice(0, 7); month === 12 ? (year++, month = 1) : month++) {
    keys.push(`${year}-${String(month).padStart(2, '0')}`)
  }
  const severalYears = first.slice(0, 4) !== last.slice(0, 4)
  return keys.map((key) => ({ key, label: MONTHS[Number(key.slice(5)) - 1] + (severalYears ? `/${key.slice(2, 4)}` : '') }))
}

/** Craques e perebas de uma temporada, em gráficos. */
export function AwardsTab({ championship }: ChampionshipTabProps) {
  const { search, filter } = useSeasonFilter(championship)
  const query = useGet<ChampionshipAwards>(`/api/championships/${championship.id}/awards${search}`)

  return (
    <Section
      title="Craques e perebas" icon="star" description="Os mais votados de cada jogo ao longo da temporada. No empate, conta para todos."
      actions={filter}
    >
      <Async query={query}>
        {({ games, hiddenGames }) => (
          <Stack sx={{ gap: 3 }}>
            {hiddenGames > 0 && <Typography fontSize={14} textColor="text.secondary">{hiddenGames === 1 ? 'Falta o seu voto em 1 jogo. O resultado dele' : `Falta o seu voto em ${hiddenGames} jogos. O resultado deles`} aparece aqui depois que você votar, na aba Jogos.</Typography>}
            {games.length === 0
              ? <EmptyState icon={<TemplateIcon name="star" size="inherit" />} message="Nenhum craque ou pereba para mostrar" description="Quem jogou vota na aba Jogos, no botão Ver jogadores." />
              : <Awards games={games} />}
          </Stack>
        )}
      </Async>
    </Section>
  )
}

function Awards({ games }: { games: GameAwards[] }) {
  const ranked = { best: tally(games, 'best'), worst: tally(games, 'worst') }
  // A mesma pessoa tem a mesma cor nos dois gráficos por mês.
  const colored = [...new Set([...ranked.best.slice(0, MAX_COLORED), ...ranked.worst.slice(0, MAX_COLORED)].map((p) => p.id))]
  const colorOf = (id: string): string | undefined => seriesColors[colored.indexOf(id)]
  const kinds = (['best', 'worst'] as const).filter((kind) => ranked[kind].length > 0)

  return (
    <>
      <CardGrid min={440}>{kinds.map((kind) => <Ranking key={kind} kind={kind} people={ranked[kind]} />)}</CardGrid>
      <CardGrid min={440}>{kinds.map((kind) => <ByMonth key={kind} kind={kind} games={games} people={ranked[kind]} colorOf={colorOf} />)}</CardGrid>
      <GameByGame games={games} />
    </>
  )
}

function Panel({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <Card padding={20}>
      <Typography component="h3" fontSize={16} fontWeight={700}>{title}</Typography>
      <Box sx={{ mt: 2 }}>{children}</Box>
    </Card>
  )
}

/** Barras em ordem: quem foi eleito mais vezes. */
function Ranking({ kind, people }: { kind: AwardKind; people: Tally[] }) {
  const { surface } = useBrand()
  const hidden = people.length - MAX_RANKED
  return (
    <Panel title={`${titles[kind]} da temporada`}>
      <Stack component="ol" sx={{ listStyle: 'none', m: 0, p: 0, gap: 1.75 }}>
        {people.slice(0, MAX_RANKED).map(({ id, name, count }) => (
          <li key={id}>
            <Progress label={name} value={(count / people[0].count) * 100} showValue formatValue={() => times(count)} color={awardColor[kind]} trackColor={surface.page} thickness={12} borderRadius={4} fontSize={14} textColor="text.primary" />
          </li>
        ))}
      </Stack>
      {hidden > 0 && <Typography fontSize={13} textColor="text.secondary">{`E mais ${hidden} ${hidden === 1 ? 'pessoa' : 'pessoas'}.`}</Typography>}
    </Panel>
  )
}

/** Colunas por mês, divididas por pessoa. Quem não está entre os primeiros de nenhum dos dois gráficos entra em "Outros". */
function ByMonth({ kind, games, people, colorOf }: { kind: AwardKind; games: GameAwards[]; people: Tally[]; colorOf: (id: string) => string | undefined }) {
  const named = people.filter((p) => colorOf(p.id))
  const months = monthsOf(games)
  const count = (matches: (id: string) => boolean) => months.map(({ key }) =>
    games.filter((game) => game.date.startsWith(key)).flatMap((game) => game[kind].people).filter((person) => person && matches(person.id)).length || null)
  const series: ChartSeries[] = named.map(({ id, name }) => ({ label: name, color: colorOf(id), data: count((other) => other === id) }))
  if (people.length > named.length) series.push({ label: 'Outros', color: otherColor, data: count((id) => !colorOf(id)) })

  return (
    <Panel title={`${titles[kind]} mês a mês`}>
      {/* A tabela do gráfico para leitores de tela é larga: sem isto, a página rolaria para o lado no celular. */}
      <Box sx={{ position: 'relative', overflow: 'hidden' }}>
        <Chart title={`${titles[kind]} mês a mês`} type="bar" stacked legend labels={months.map((m) => m.label)} series={series} chartHeight={280} formatValue={(value) => (value !== null && Number.isInteger(value) ? String(value) : '')} />
      </Box>
    </Panel>
  )
}

/** Um cartão por jogo, do primeiro ao último da temporada. */
function GameByGame({ games }: { games: GameAwards[] }) {
  const { surface } = useBrand()
  return (
    <Box>
      <Typography component="h3" fontSize={16} fontWeight={700}>Jogo a jogo</Typography>
      <Box sx={{ mt: 1.5 }}>
        <CardGrid min={210}>
          {games.map((game) => (
            <Card key={game.gameDayId} padding={14} backgroundColor={surface.soft}>
              <Stack direction="row" sx={{ gap: 1, alignItems: 'center', justifyContent: 'space-between' }}>
                <Link href={`/jogos/${game.gameDayId}`} fontWeight={600}>{formatDate(game.date)}</Link>
                {game.isOpen && <Chip label="parcial" color="neutral" />}
              </Stack>
              <Winner kind="best" award={game.best} />
              <Winner kind="worst" award={game.worst} />
            </Card>
          ))}
        </CardGrid>
      </Box>
    </Box>
  )
}

function Winner({ kind, award }: { kind: AwardKind; award: Award }) {
  return (
    <Box sx={{ mt: 1, pl: 1.25, borderLeft: `4px solid ${awardColor[kind]}` }}>
      <Typography fontSize={13} textColor="text.secondary">{kind === 'best' ? 'Craque' : 'Pereba'}</Typography>
      <Typography fontSize={15} fontWeight={700}>{award.votes > 0 ? namesOf(award) : 'Sem votos'}</Typography>
      {award.votes > 0 && <Typography fontSize={13} textColor="text.secondary">{award.votes} {award.votes === 1 ? 'voto' : 'votos'}{award.people.length > 1 && ' cada'}</Typography>}
    </Box>
  )
}
