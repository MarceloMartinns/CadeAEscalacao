import { Button, Card } from '@tessera-ts/assets'
import { EmptyState } from '@tessera-ts/templates'
import { useNavigate } from 'react-router'
import { Page } from '../components/Page'

export function NotFoundPage() {
  const navigate = useNavigate()
  return (
    <Page title="Página não encontrada">
      <Card padding={24} borderRadius={16}><EmptyState icon="search" message="Este endereço não existe." action={<Button onClick={() => navigate('/')}>Ir para o início</Button>} /></Card>
    </Page>
  )
}
