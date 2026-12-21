import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, TextField, Typography } from '@tessera-ts/assets'
import { DescriptionList } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction } from '../../api/client'
import type { Season } from '../../api/types'
import { FormDrawer } from '../../components/SideDrawer'
import { PeriodFields, toPeriod, type PeriodDraft } from '../../components/PeriodFields'
import { RankingFields } from '../../components/RankingFields'
import { Columns, Row, Rows, Section } from '../../components/Section'
import { TeamColor } from '../../components/TeamColor'
import { formatDate, parseDate } from '../../lib/format'
import { dayLabel, modalityLabel, substituteOrderLabel } from '../../lib/labels'
import { defaultRanking, describeRanking } from '../../lib/ranking'
import { SIDES, teamsOf } from '../../lib/teams'
import { ChampionshipForm } from './ChampionshipForm'
import type { ChampionshipTabProps } from './ChampionshipPage'

export function SettingsTab({ championship }: ChampionshipTabProps) {
  const { run, pending } = useAction()
  const [open, setOpen] = useState<'settings' | 'season' | null>(null)
  /** Temporada aberta para editar; nula ao criar. */
  const [season, setSeason] = useState<Season | null>(null)
  const [name, setName] = useState('')
  const [dates, setDates] = useState<PeriodDraft>({ startsOn: null, endsOn: null })
  const [ranking, setRanking] = useState(defaultRanking)
  const period = toPeriod(dates)
  const { settings, isBoard, seasons, allowsDraw } = championship
  const { scoring, substitutes } = settings
  const teams = teamsOf(settings)
  const url = `/api/championships/${championship.id}`
  const close = () => setOpen(null)

  function openSeason(edited?: Season) {
    setSeason(edited ?? null)
    setName(edited?.name ?? '')
    setDates({ startsOn: edited ? parseDate(edited.startsOn) : null, endsOn: edited ? parseDate(edited.endsOn) : null })
    // A temporada nova começa com os critérios da mais recente.
    setRanking((edited ?? seasons[0])?.ranking ?? defaultRanking)
    setOpen('season')
  }

  return (
    <>
      <Columns>
      <Section title="Regras" icon="settings" actions={isBoard && <Button variant="outlined" onClick={() => setOpen('settings')}>Editar</Button>}>
        <DescriptionList
          columns={2}
          items={[
            { label: 'Modalidade', value: modalityLabel[settings.modality] },
            { label: 'Jogadores por time', value: settings.playersPerSide },
            { label: 'Dia e horário', value: [dayLabel[settings.matchDay], settings.startTime?.slice(0, 5)].filter(Boolean).join(', ') },
            {
              label: 'Times',
              value: <>{SIDES.map((side) => <Stack key={side} component="span" direction="row" sx={{ gap: 1, alignItems: 'center' }}><TeamColor color={teams[side].color} />{teams[side].name}</Stack>)}</>,
            },
            { label: 'Local', value: settings.location ?? undefined },
            { label: 'Pontos', value: `Vitória ${scoring.win}, ${allowsDraw ? `empate ${scoring.draw}, ` : ''}derrota ${scoring.loss}` },
            {
              label: 'Vagas dos suplentes',
              value: `${substituteOrderLabel[substitutes.order]}${substitutes.order === 'RecentAppearances' ? ` (${substitutes.recentGames})` : ''}${substitutes.fixedFirst ? '; fixos primeiro' : ''}`,
            },
          ]}
        />
      </Section>
      <Section title="Temporadas" icon="calendar" description="A classificação soma os jogos entre as datas. Os critérios só mudam antes de a temporada começar." actions={isBoard && <Button variant="outlined" onClick={() => openSeason()}>Criar temporada</Button>}>
        {seasons.length === 0 ? <Typography textColor="text.secondary">Nenhuma temporada. A classificação soma todos os jogos.</Typography> : (
          <Rows label="Temporadas">
            {seasons.map((item) => (
              <Row key={item.id} end={isBoard && <>
                <Button size="small" variant="outlined" aria-label={`Editar ${item.name}`} onClick={() => openSeason(item)}>Editar</Button>
                <Button size="small" variant="text" textColor="error.main" disabled={pending} aria-label={`Excluir ${item.name}`} onClick={() => void run(() => api.delete(`${url}/seasons/${item.id}`), 'Temporada excluída. Os jogos continuam salvos.')}>Excluir</Button>
              </>}>
                <Box sx={{ minWidth: 0 }}>
                  <Typography fontWeight={600}>{item.name}</Typography>
                  <Typography fontSize={14} textColor="text.secondary">{formatDate(item.startsOn)} a {formatDate(item.endsOn)}</Typography>
                  <Typography fontSize={14} textColor="text.secondary">Critérios: {describeRanking(item.ranking, settings.modality)}</Typography>
                </Box>
              </Row>
            ))}
          </Rows>
        )}
      </Section>
      </Columns>
      {open === 'settings' && (
        <ChampionshipForm title="Editar regras" submitLabel="Salvar" initial={settings} pending={pending} onClose={close} onSave={(body) => void run(() => api.put(url, body), 'Regras salvas.').then((ok) => ok && close())} />
      )}
      {open === 'season' && (
        <FormDrawer
          title={season ? 'Editar temporada' : 'Criar temporada'} submitLabel="Salvar" pending={pending} disabled={!name.trim() || !period} onClose={close}
          onSubmit={() => void run(() => season ? api.put(`${url}/seasons/${season.id}`, { name, ...period, ranking }) : api.post(`${url}/seasons`, { name, ...period, ranking }), 'Temporada salva.').then((ok) => ok && close())}
        >
          <TextField label="Nome" required autoFocus value={name} onChange={setName} placeholder="1º semestre 2027" maxLength={80} />
          <PeriodFields value={dates} onChange={setDates} />
          <RankingFields modality={settings.modality} value={ranking} onChange={setRanking} locked={season?.hasStarted} />
        </FormDrawer>
      )}
    </>
  )
}
