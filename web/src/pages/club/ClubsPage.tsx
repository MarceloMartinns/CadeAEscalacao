import Stack from '@mui/material/Stack'
import { Button, Chip, TextField, Typography } from '@tessera-ts/assets'
import { EmptyState } from '@tessera-ts/templates'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { ClubSummary, CreatedId } from '../../api/types'
import { Async } from '../../components/Async'
import { FormModal } from '../../components/FormModal'
import { Page } from '../../components/Page'
import { HeroButton } from '../../components/PageHero'
import { CardGrid, Columns, LinkCard, Row, Rows, Section } from '../../components/Section'
import { roleLabel } from '../../lib/labels'

const members = (count: number) => `${count} ${count === 1 ? 'membro' : 'membros'}`

export function ClubsPage() {
  const navigate = useNavigate()
  const clubs = useGet<ClubSummary[]>('/api/clubs')
  const { run, pending } = useAction()
  const [creating, setCreating] = useState(false)
  const [name, setName] = useState('')
  const [text, setText] = useState('')
  const [searched, setSearched] = useState<string | null>(null)
  const results = useGet<ClubSummary[]>(searched ? `/api/clubs/search?text=${encodeURIComponent(searched)}` : null)

  return (
    <Page title="Clubes" icon="groups" subtitle="Seus clubes e os que você pode entrar." actions={<HeroButton onClick={() => setCreating(true)}>Criar clube</HeroButton>}>
      <Columns>
      <Section title="Meus clubes" icon="groups">
        <Async query={clubs}>
          {(list) => list.length === 0 ? (
            <EmptyState icon="person" message="Você ainda não participa de nenhum clube." description="Procure pelo nome ou crie o seu." />
          ) : (
            <CardGrid>
              {list.map((club) => (
                <LinkCard key={club.id} href={`/clubes/${club.id}`} title={club.name}>
                  <Chip label={roleLabel[club.myRole!]} color={club.myRole === 'Member' ? 'neutral' : 'success'} />
                  <Typography fontSize={14} textColor="text.secondary">{members(club.memberCount)}</Typography>
                </LinkCard>
              ))}
            </CardGrid>
          )}
        </Async>
      </Section>

      <Section title="Entrar em um clube" icon="search" description="A diretoria do clube recebe seu pedido. Se você já joga lá, ela liga sua conta ao seu histórico.">
        <form onSubmit={(event) => { event.preventDefault(); setSearched(text.trim()) }}>
          <Stack direction="row" spacing={1} sx={{ alignItems: 'center', mb: searched ? 2 : 0 }}>
            <TextField label="Nome do clube" value={text} onChange={setText} size="small" />
            <Button type="submit" variant="outlined" disabled={text.trim().length < 2}>Procurar</Button>
          </Stack>
        </form>
        {searched && (
          <Async query={results}>
            {(list) => list.length === 0 ? <Typography>Nenhum clube com esse nome.</Typography> : (
              <Rows label="Clubes encontrados">
                {list.map((club) => (
                  <Row
                    key={club.id}
                    person={club.name}
                    end={club.myRole ? <Chip label="Você participa" color="success" /> : club.hasPendingRequest ? <Chip label="Pedido enviado" color="info" /> : (
                      <Button size="small" disabled={pending} aria-label={`Pedir para entrar em ${club.name}`} onClick={() => void run(() => api.post(`/api/clubs/${club.id}/join-requests`), 'Pedido enviado para a diretoria.')}>
                        Pedir para entrar
                      </Button>
                    )}
                  >
                    <Typography fontWeight={600}>{club.name}</Typography>
                    <Typography fontSize={14} textColor="text.secondary">{members(club.memberCount)}</Typography>
                  </Row>
                ))}
              </Rows>
            )}
          </Async>
        )}
      </Section>
      </Columns>

      {creating && (
        <FormModal
          title="Criar clube" submitLabel="Criar clube" pending={pending} disabled={!name.trim()} onClose={() => setCreating(false)}
          onSubmit={() => void run(async () => {
            const { id } = await api.post<CreatedId>('/api/clubs', { name })
            navigate(`/clubes/${id}`)
          }, 'Clube criado.')}
        >
          <Typography fontSize={14} textColor="text.secondary">Você será o presidente.</Typography>
          <TextField label="Nome do clube" required autoFocus value={name} onChange={setName} maxLength={80} />
        </FormModal>
      )}
    </Page>
  )
}
