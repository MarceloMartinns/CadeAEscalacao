import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Avatar, Button, Card, Chip, Typography } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../api/client'
import type { ReportedImage } from '../api/types'
import { Async } from '../components/Async'
import { Page } from '../components/Page'
import { CardGrid } from '../components/Section'
import { FormDrawer } from '../components/SideDrawer'
import { formatDateTime } from '../lib/format'
import { countOf, reportReasonLabel } from '../lib/labels'

const describe = ({ name, isCrest }: ReportedImage) => `${isCrest ? 'o escudo do' : 'a foto de'} ${name}`

/** Fotos e escudos denunciados que esta pessoa pode analisar: da diretoria ou do administrador do sistema. */
export function ReportsPage() {
  const query = useGet<ReportedImage[]>('/api/image-reports')
  const { run, pending } = useAction()
  const [removing, setRemoving] = useState<ReportedImage | null>(null)
  return (
    <Page title="Fotos denunciadas" icon="warning" subtitle="Veja cada imagem e decida se ela continua no sistema." clubId={null} breadcrumbs={[{ label: 'Início', href: '/' }, { label: 'Fotos denunciadas' }]}>
      <Async query={query}>
        {(images) => images.length === 0 ? (
          <Card padding={24} borderRadius={16}><EmptyState icon={<TemplateIcon name="check" size="inherit" />} message="Nenhuma foto para analisar." /></Card>
        ) : (
          <CardGrid min={300}>
            {images.map((image) => (
              <Card key={image.id} padding={20} borderRadius={16}>
                <Stack component="article" aria-label={image.name} sx={{ gap: 1.5, alignItems: 'center', textAlign: 'center' }}>
                  <Avatar name={image.name} src={image.imageUrl ?? undefined} size={200} variant="rounded" borderRadius={16} />
                  <Box>
                    <Typography component="h2" fontSize={18} fontWeight={700}>{image.name}</Typography>
                    <Typography fontSize={14} textColor="text.secondary">{image.isCrest ? 'Escudo de clube' : 'Foto de pessoa'} · {countOf(image.reports, ['denúncia', 'denúncias'])} · {formatDateTime(image.firstReportedAt)}</Typography>
                  </Box>
                  <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap', justifyContent: 'center' }}>
                    {image.reasons.map((reason) => <Chip key={reason} label={reportReasonLabel[reason]} color="warning" />)}
                  </Stack>
                  <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap', justifyContent: 'center' }}>
                    <Button variant="outlined" disabled={pending} aria-label={`Manter ${describe(image)}`} onClick={() => void run(() => api.post(`/api/image-reports/${image.id}/dismissal`), 'A imagem continua, e a denúncia saiu da lista.')}>Manter</Button>
                    <Button disabled={pending} backgroundColor="#B91C1C" hover={{ backgroundColor: '#991B1B' }} aria-label={`Remover ${describe(image)}`} onClick={() => setRemoving(image)}>Remover</Button>
                  </Stack>
                </Stack>
              </Card>
            ))}
          </CardGrid>
        )}
      </Async>
      {removing && (
        <FormDrawer
          danger title="Remover imagem" submitLabel="Remover" pending={pending} onClose={() => setRemoving(null)}
          onSubmit={() => void run(() => api.post(`/api/image-reports/${removing.id}/removal`), 'Imagem removida.').then((ok) => ok && setRemoving(null))}
        >
          <Typography>Remover {describe(removing)}? A imagem é apagada e não dá para desfazer. No lugar dela aparecem as iniciais, e outra pode ser enviada depois.</Typography>
        </FormDrawer>
      )}
    </Page>
  )
}
