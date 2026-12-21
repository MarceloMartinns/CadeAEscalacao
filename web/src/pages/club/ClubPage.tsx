import { useState } from 'react'
import { useParams } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { ClubDetails } from '../../api/types'
import { Async } from '../../components/Async'
import { Page, PageTabs } from '../../components/Page'
import { HeroButton, HeroChip } from '../../components/PageHero'
import { countryName } from '../../lib/countries'
import { saveImage } from '../../lib/image'
import { modalityLabel, roleLabel } from '../../lib/labels'
import { ClubForm } from './ClubForm'
import { CompetitionsTab } from './CompetitionsTab'
import { FriendliesTab } from './FriendliesTab'
import { MembersTab } from './MembersTab'
import { SkillsTab } from './SkillsTab'

export interface ClubTabProps { club: ClubDetails; isBoard: boolean }

export function ClubPage() {
  const { id } = useParams()
  const query = useGet<ClubDetails>(`/api/clubs/${id}`)
  const { run, pending } = useAction()
  const [editing, setEditing] = useState(false)
  const data = query.data
  const profile = data?.profile
  return (
    <Page
      clubId={id}
      title={profile?.name ?? 'Clube'}
      icon="club"
      crestUrl={data?.crestUrl}
      subtitle={data && profile && [
        profile.nickname !== profile.name && profile.nickname,
        [profile.region, countryName(profile.country)].filter(Boolean).join(', '),
        profile.modalities.map((modality) => modalityLabel[modality]).join(', '),
        `${data.members.length} ${data.members.length === 1 ? 'membro' : 'membros'}`,
      ].filter(Boolean).join(' · ')}
      badges={data && <><HeroChip label={roleLabel[data.myRole]} />{!data.profile.isPublic && <HeroChip label="Privado" />}</>}
      actions={data && data.myRole !== 'Member' && <HeroButton onClick={() => setEditing(true)}>Editar clube</HeroButton>}
      breadcrumbs={[{ label: 'Clubes', href: '/clubes' }, { label: profile?.name ?? 'Clube' }]}
    >
      <Async query={query}>
        {(club) => {
          const props = { club, isBoard: club.myRole !== 'Member' }
          const requests = club.joinRequests.length
          return (
            <PageTabs
              label="Seções do clube"
              tabs={[
                { value: 'campeonatos', label: 'Campeonatos', content: <CompetitionsTab {...props} /> },
                { value: 'membros', label: requests ? `Membros (${requests} ${requests === 1 ? 'pedido' : 'pedidos'})` : 'Membros', content: <MembersTab {...props} /> },
                { value: 'amistosos', label: 'Amistosos', content: <FriendliesTab {...props} /> },
                { value: 'habilidades', label: 'Habilidades', content: <SkillsTab {...props} /> },
              ]}
            />
          )
        }}
      </Async>
      {editing && data && (
        <ClubForm
          title="Editar clube" submitLabel="Salvar" club={data} pending={pending} onClose={() => setEditing(false)}
          onSubmit={({ profile: body, crest, vicePresidentIds }) => void run(async () => {
            await api.put(`/api/clubs/${id}`, body)
            await saveImage(`/api/clubs/${id}/crest`, crest)
            if (vicePresidentIds) await api.put(`/api/clubs/${id}/vice-presidents`, { personIds: vicePresidentIds })
          }, 'Clube salvo.').then((ok) => ok && setEditing(false))}
        />
      )}
    </Page>
  )
}
