import { Button, TextField, Typography } from '@tessera-ts/assets'
import { DescriptionList } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction } from '../../api/client'
import type { Season } from '../../api/types'
import { FormModal } from '../../components/FormModal'
import { PeriodFields, toPeriod, type PeriodDraft } from '../../components/PeriodFields'
import { Columns, Row, Rows, Section } from '../../components/Section'
import { formatDate, parseDate } from '../../lib/format'
import { dayLabel, modalityLabel, substituteOrderLabel } from '../../lib/labels'
import { ChampionshipForm } from './ChampionshipForm'
import type { ChampionshipTabProps } from './ChampionshipPage'

export function SettingsTab({ championship }: ChampionshipTabProps) {
  const { run, pending } = useAction()
  const [open, setOpen] = useState<'settings' | 'season' | null>(null)
  const [seasonId, setSeasonId] = useState<string | null>(null)
  const [name, setName] = useState('')
  const [dates, setDates] = useState<PeriodDraft>({ startsOn: null, endsOn: null })
  const period = toPeriod(dates)
  const { settings, isBoard, seasons, allowsDraw } = championship
  const { scoring, substitutes } = settings
  const url = `/api/championships/${championship.id}`
  const close = () => setOpen(null)

  function openSeason(season?: Season) {
    setSeasonId(season?.id ?? null)
    setName(season?.name ?? '')
    setDates({ startsOn: season ? parseDate(season.startsOn) : null, endsOn: season ? parseDate(season.endsOn) : null })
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
            { label: 'Local', value: settings.location ?? undefined },
            { label: 'Pontos', value: `Vitória ${scoring.win}, ${allowsDraw ? `empate ${scoring.draw}, ` : ''}derrota ${scoring.loss}` },
            {
              label: 'Vagas dos suplentes',
              value: `${substituteOrderLabel[substitutes.order]}${substitutes.order === 'RecentAppearances' ? ` (${substitutes.recentGames})` : ''}${substitutes.fixedFirst ? '; fixos primeiro' : ''}`,
            },
          ]}
        />
      </Section>
      <Section title="Temporadas" icon="calendar" description="A classificação soma os jogos entre as datas." actions={isBoard && <Button variant="outlined" onClick={() => openSeason()}>Criar temporada</Button>}>
        {seasons.length === 0 ? <Typography textColor="text.secondary">Nenhuma temporada. A classificação soma todos os jogos.</Typography> : (
          <Rows label="Temporadas">
            {seasons.map((season) => (
              <Row key={season.id} end={isBoard && <>
                <Button size="small" variant="outlined" aria-label={`Editar ${season.name}`} onClick={() => openSeason(season)}>Editar</Button>
                <Button size="small" variant="text" textColor="error.main" disabled={pending} aria-label={`Excluir ${season.name}`} onClick={() => void run(() => api.delete(`${url}/seasons/${season.id}`), 'Temporada excluída. Os jogos continuam salvos.')}>Excluir</Button>
              </>}>
                <Typography fontWeight={600}>{season.name}</Typography>
                <Typography fontSize={14} textColor="text.secondary">{formatDate(season.startsOn)} a {formatDate(season.endsOn)}</Typography>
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
        <FormModal
          title={seasonId ? 'Editar temporada' : 'Criar temporada'} submitLabel="Salvar" pending={pending} disabled={!name.trim() || !period} onClose={close}
          onSubmit={() => void run(() => seasonId ? api.put(`${url}/seasons/${seasonId}`, { name, ...period }) : api.post(`${url}/seasons`, { name, ...period }), 'Temporada salva.').then((ok) => ok && close())}
        >
          <TextField label="Nome" required autoFocus value={name} onChange={setName} placeholder="1º semestre 2027" maxLength={80} />
          <PeriodFields value={dates} onChange={setDates} />
        </FormModal>
      )}
    </>
  )
}
