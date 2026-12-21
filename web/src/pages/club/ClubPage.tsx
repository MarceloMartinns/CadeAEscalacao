import { Chip } from '@tessera-ts/assets'
import { useParams } from 'react-router'
import { useGet } from '../../api/client'
import type { ClubDetails } from '../../api/types'
import { Async } from '../../components/Async'
import { Page, PageTabs } from '../../components/Page'
import { roleLabel } from '../../lib/labels'
import { green } from '../../theme/tessera'
import { CompetitionsTab } from './CompetitionsTab'
import { FriendliesTab } from './FriendliesTab'
import { MembersTab } from './MembersTab'
import { SkillsTab } from './SkillsTab'
import { TeamsTab } from './TeamsTab'

export interface ClubTabProps { club: ClubDetails; isBoard: boolean }

export function ClubPage() {
  const { id } = useParams()
  const query = useGet<ClubDetails>(`/api/clubs/${id}`)
  const data = query.data
  return (
    <Page
      title={data?.name ?? 'Clube'}
      icon="club"
      subtitle={data && `${data.members.length} ${data.members.length === 1 ? 'membro' : 'membros'}`}
      badges={data && <Chip label={roleLabel[data.myRole]} backgroundColor="#FFFFFF" textColor={green.dark} />}
      breadcrumbs={[{ label: 'Clubes', href: '/clubes' }, { label: data?.name ?? 'Clube' }]}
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
                { value: 'equipes', label: 'Equipes', content: <TeamsTab {...props} /> },
                { value: 'amistosos', label: 'Amistosos', content: <FriendliesTab {...props} /> },
                { value: 'habilidades', label: 'Habilidades', content: <SkillsTab {...props} /> },
              ]}
            />
          )
        }}
      </Async>
    </Page>
  )
}
