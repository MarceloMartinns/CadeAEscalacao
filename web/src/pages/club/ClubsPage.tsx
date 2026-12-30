import Stack from '@mui/material/Stack'
import { Button, Chip, TextField, Typography } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { ClubProfile, ClubSummary, CreatedId } from '../../api/types'
import { Async } from '../../components/Async'
import { ClubAvatar } from '../../components/ClubAvatar'
import { Page } from '../../components/Page'
import { HeroButton } from '../../components/PageHero'
import { ReportImage } from '../../components/ReportImage'
import { CardGrid, Columns, LinkCard, Row, Rows, Section } from '../../components/Section'
import { countryName } from '../../lib/countries'
import { saveImage } from '../../lib/image'
import { modalityLabel, roleLabel } from '../../lib/labels'
import { ClubForm } from './ClubForm'

const members = (count: number) => `${count} ${count === 1 ? 'membro' : 'membros'}`
const about = ({ region, country, modalities }: ClubProfile) =>
  `${region ?? countryName(country)} · ${modalities.map((modality) => modalityLabel[modality]).join(', ')}`

export function ClubsPage() {
  const navigate = useNavigate()
  const clubs = useGet<ClubSummary[]>('/api/clubs')
  const { run, pending } = useAction()
  const [creating, setCreating] = useState(false)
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
                <LinkCard key={club.id} href={`/clubes/${club.id}`} title={club.profile.name} subtitle={about(club.profile)} start={<ClubAvatar club={club} />}>
                  <Chip label={roleLabel[club.myRole!]} color={club.myRole === 'Member' ? 'neutral' : 'success'} />
                  {!club.profile.isPublic && <Chip label="Privado" color="neutral" />}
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
            {(list) => list.length === 0 ? (
              <EmptyState icon={<TemplateIcon name="search" size="inherit" />} message="Nenhum clube encontrado" description={`Não há clube público com “${searched}” no nome ou no apelido.`} />
            ) : (
              <Rows label="Clubes encontrados">
                {list.map((club) => (
                  <Row
                    key={club.id}
                    end={(
                      <>
                        {club.myRole ? <Chip label="Você participa" color="success" /> : club.hasPendingRequest ? <Chip label="Pedido enviado" color="info" /> : (
                          <Button size="small" disabled={pending} aria-label={`Pedir para entrar em ${club.profile.name}`} onClick={() => void run(() => api.post(`/api/clubs/${club.id}/join-requests`), 'Pedido enviado para a diretoria.')}>
                            Pedir para entrar
                          </Button>
                        )}
                        {!club.myRole && <ReportImage compact clubId={club.id} name={club.profile.name} imageUrl={club.crestUrl} />}
                      </>
                    )}
                  >
                    <ClubAvatar club={club} size={36} />
                    <Typography fontWeight={600}>{club.profile.name}</Typography>
                    <Typography fontSize={14} textColor="text.secondary">{about(club.profile)} · {members(club.memberCount)}</Typography>
                  </Row>
                ))}
              </Rows>
            )}
          </Async>
        )}
      </Section>
      </Columns>

      {creating && (
        <ClubForm
          title="Criar clube" submitLabel="Criar clube" pending={pending} onClose={() => setCreating(false)}
          onSubmit={({ profile, contact, crest }) => void run(async () => {
            const { id } = await api.post<CreatedId>('/api/clubs', profile)
            // O clube já existe: se o contato ou o escudo falhar, a pessoa está na tela dele e tenta de novo em Editar clube.
            navigate(`/clubes/${id}`)
            if (contact) await api.put(`/api/clubs/${id}/contact`, contact)
            await saveImage(`/api/clubs/${id}/crest`, crest)
          }, 'Clube criado. Você é o presidente.')}
        />
      )}
    </Page>
  )
}
