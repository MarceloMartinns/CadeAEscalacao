import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, DatePicker, IconButton, NumberField, Select, TextField, Typography } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { ClubDetails, ClubRecord, ClubRecords, RecordMark, RecordSeason } from '../../api/types'
import { Async } from '../../components/Async'
import { ItemCard, ItemCards } from '../../components/ItemCard'
import { Row, Rows, Section } from '../../components/Section'
import { FormDrawer, SideDrawer } from '../../components/SideDrawer'
import { formatDate, parseDate, toIsoDate } from '../../lib/format'
import { bestOf } from '../../lib/records'
import { useBrand } from '../../theme/brand'
import type { ClubTabProps } from './ClubPage'

const TOTAL = 'total'
const NO_SEASON = 'nenhuma'

const seasonLabel = (season: RecordSeason) => `${season.championshipName} · ${season.seasonName}`

/** Recordes do clube: a diretoria lança as marcas; o filtro mostra uma temporada ou o total. */
export function RecordsTab({ club }: ClubTabProps) {
  const records = useGet<ClubRecords>(`/api/clubs/${club.id}/records`)
  const { main } = useBrand()
  const [filter, setFilter] = useState(TOTAL)
  const [creating, setCreating] = useState(false)
  const [editingId, setEditingId] = useState<string | null>(null)

  return (
    <Async query={records}>
      {(data) => {
        const seasonId = filter === TOTAL ? null : filter
        const seasonsById = new Map(data.seasons.map((s) => [s.seasonId, s]))
        const editing = data.records.find((r) => r.id === editingId)
        return (
          <>
            <Section
              title="Recordes" icon="trophy" description="Recordes a serem batidos."
              actions={data.canManage && <Button aria-haspopup="dialog" onClick={() => setCreating(true)}>Novo recorde</Button>}
            >
              <Box sx={{ maxWidth: 420, mb: 2 }}>
                <Select
                  label="Temporada" value={filter} onChange={(value) => setFilter(value ?? TOTAL)}
                  options={[{ value: TOTAL, label: 'Total (todos os tempos)' }, ...data.seasons.map((s) => ({ value: s.seasonId, label: seasonLabel(s) }))]}
                />
              </Box>
              {data.records.length === 0
                ? <EmptyState icon={<TemplateIcon name="trophy" size="inherit" />} message="Nenhum recorde ainda" description={data.canManage ? 'Crie um recorde, como "Gols em 1 jogo", e lance as marcas dos jogadores.' : 'Quando a diretoria lançar os recordes, eles aparecem aqui.'} />
                : (
                  <ItemCards label="Recordes" min={480}>
                    {data.records.map((record) => {
                      const best = bestOf(record, seasonId)
                      return (
                        <ItemCard
                          key={record.id}
                          onOpen={data.canManage ? () => setEditingId(record.id) : undefined}
                          end={<Typography component="p" fontSize={32} fontWeight={700} textColor={main}>{best?.value ?? '–'}</Typography>}
                        >
                          <Typography component="h3" fontWeight={700}>{record.title}</Typography>
                          {best
                            ? best.holders.map((holder) => (
                              <Typography key={holder.id} fontSize={14}>
                                <strong>{holder.person.name}</strong>{' '}
                                <Typography component="span" fontSize={13} textColor="text.secondary">{whenOf(holder, seasonId ? undefined : seasonsById.get(holder.seasonId ?? ''))}</Typography>
                              </Typography>
                            ))
                            : <Typography fontSize={14} textColor="text.secondary">Sem marca nesta temporada</Typography>}
                        </ItemCard>
                      )
                    })}
                  </ItemCards>
                )}
            </Section>
            {creating && <RecordNameForm clubId={club.id} onClose={() => setCreating(false)} onCreated={setEditingId} />}
            {editing && <RecordDrawer club={club} record={editing} seasons={data.seasons} onClose={() => setEditingId(null)} />}
          </>
        )
      }}
    </Async>
  )
}

/** Data do feito ou, sem ela, a temporada (só no total, onde a temporada não está no filtro). */
function whenOf(mark: RecordMark, season?: RecordSeason) {
  if (mark.date) return formatDate(mark.date)
  return season?.seasonName ?? ''
}

function RecordNameForm({ clubId, record, onClose, onCreated }: { clubId: string; record?: ClubRecord; onClose: () => void; onCreated?: (id: string) => void }) {
  const { run, pending } = useAction()
  const [title, setTitle] = useState(record?.title ?? '')
  return (
    <FormDrawer
      title={record ? 'Renomear recorde' : 'Novo recorde'} submitLabel={record ? 'Salvar' : 'Criar'} pending={pending} disabled={!title.trim()} onClose={onClose}
      onSubmit={() => {
        let id = ''
        void run(async () => {
          if (record) await api.put(`/api/records/${record.id}`, { title: title.trim() })
          else id = (await api.post<{ id: string }>(`/api/clubs/${clubId}/records`, { title: title.trim() })).id
        }, record ? 'Recorde salvo.' : 'Recorde criado. Agora lance as marcas.').then((ok) => {
          if (!ok) return
          onClose()
          if (id) onCreated?.(id)
        })
      }}
    >
      <TextField label="Recorde" required value={title} onChange={setTitle} maxLength={80} helperText='Ex.: "Gols em 1 jogo", "Vitórias seguidas".' />
    </FormDrawer>
  )
}

interface MarkForm { id: string | null; personId: string | null; value: number | null; seasonId: string | null; date: Date | null }

const emptyMark: MarkForm = { id: null, personId: null, value: null, seasonId: null, date: null }

/** Marcas de um recorde, para a diretoria lançar, corrigir e apagar. */
function RecordDrawer({ club, record, seasons, onClose }: { club: ClubDetails; record: ClubRecord; seasons: RecordSeason[]; onClose: () => void }) {
  const { run, pending } = useAction()
  const [form, setForm] = useState<MarkForm>(emptyMark)
  const [mode, setMode] = useState<'marks' | 'rename' | 'delete'>('marks')
  const seasonsById = new Map(seasons.map((s) => [s.seasonId, s]))
  // Quem saiu do clube continua dono das marcas que já tinha.
  const people = new Map([...club.members.map((m) => m.person), ...record.marks.map((m) => m.person)].map((p) => [p.id, p]))
  const set = (change: Partial<MarkForm>) => setForm({ ...form, ...change })

  if (mode === 'rename') return <RecordNameForm clubId={club.id} record={record} onClose={() => setMode('marks')} />
  if (mode === 'delete') {
    return (
      <FormDrawer
        title="Apagar recorde" submitLabel="Apagar" danger pending={pending} onClose={() => setMode('marks')}
        onSubmit={() => void run(() => api.delete(`/api/records/${record.id}`), 'Recorde apagado.').then((ok) => ok && onClose())}
      >
        <Typography>O recorde "{record.title}" e todas as marcas dele vão sumir. Não dá para desfazer.</Typography>
      </FormDrawer>
    )
  }

  const save = () => {
    const body = { personId: form.personId, value: form.value, seasonId: form.seasonId, date: form.date ? toIsoDate(form.date) : null }
    void run(
      () => (form.id ? api.put(`/api/records/${record.id}/marks/${form.id}`, body) : api.post(`/api/records/${record.id}/marks`, body)),
      form.id ? 'Marca corrigida.' : 'Marca lançada.',
    ).then((ok) => ok && setForm(emptyMark))
  }

  return (
    <SideDrawer
      title={record.title} onClose={onClose} onSubmit={save}
      footer={(
        <>
          <Button variant="text" onClick={onClose}>Fechar</Button>
          <Button type="submit" disabled={pending || !form.personId || form.value === null}>{form.id ? 'Salvar marca' : 'Lançar marca'}</Button>
        </>
      )}
    >
      <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>
        <Button size="small" variant="outlined" onClick={() => setMode('rename')}>Renomear</Button>
        <Button size="small" variant="text" onClick={() => setMode('delete')}>Apagar recorde</Button>
      </Stack>

      <Typography component="h3" fontSize={16} fontWeight={700}>{form.id ? 'Corrigir marca' : 'Nova marca'}</Typography>
      <Select
        label="Jogador" required searchable value={form.personId} onChange={(personId) => set({ personId })} noOptionsText="Ninguém com esse nome"
        options={[...people.values()].sort((a, b) => a.name.localeCompare(b.name)).map((p) => ({ value: p.id, label: p.name }))}
      />
      <NumberField label="Valor" required min={0} max={100000} value={form.value} onChange={(value) => set({ value })} />
      <Select
        label="Temporada" value={form.seasonId ?? NO_SEASON} onChange={(value) => set({ seasonId: value === NO_SEASON ? null : value })}
        options={[{ value: NO_SEASON, label: 'Fora das temporadas (conta só no total)' }, ...seasons.map((s) => ({ value: s.seasonId, label: seasonLabel(s) }))]}
      />
      <DatePicker label="Dia do feito (opcional)" disableFuture value={form.date} onChange={(date) => set({ date })} />
      {form.id && <Box><Button variant="text" onClick={() => setForm(emptyMark)}>Cancelar a correção</Button></Box>}

      <Typography component="h3" fontSize={16} fontWeight={700}>Marcas</Typography>
      {record.marks.length === 0
        ? <Typography textColor="text.secondary">Nenhuma marca lançada.</Typography>
        : (
          <Rows label="Marcas" min={720}>
            {record.marks.map((mark) => (
              <Row
                key={mark.id} person={mark.person}
                end={(
                  <>
                    <IconButton size="small" iconColor="primary.main" icon={<TemplateIcon name="edit" size="inherit" />} label={`Corrigir a marca de ${mark.person.name} (${mark.value})`}
                      onClick={() => setForm({ id: mark.id, personId: mark.person.id, value: mark.value, seasonId: mark.seasonId, date: mark.date ? parseDate(mark.date) : null })} />
                    <IconButton size="small" iconColor="error.main" icon={<TemplateIcon name="delete" size="inherit" />} label={`Apagar a marca de ${mark.person.name} (${mark.value})`} disabled={pending}
                      onClick={() => void run(() => api.delete(`/api/records/${record.id}/marks/${mark.id}`), 'Marca apagada.')} />
                  </>
                )}
              >
                <Box sx={{ minWidth: 0 }}>
                  <Typography fontWeight={600}>{mark.person.name}: {mark.value}</Typography>
                  <Typography fontSize={13} textColor="text.secondary">
                    {[mark.seasonId && seasonsById.get(mark.seasonId)?.seasonName, mark.date && formatDate(mark.date)].filter(Boolean).join(' · ') || 'Sem temporada'}
                  </Typography>
                </Box>
              </Row>
            ))}
          </Rows>
        )}
    </SideDrawer>
  )
}
