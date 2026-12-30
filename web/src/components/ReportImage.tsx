import { Button, IconButton, Select, Typography } from '@tessera-ts/assets'
import { TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../api/client'
import type { ImageReportReason, Me } from '../api/types'
import { reportReasonLabel } from '../lib/labels'
import { FormDrawer } from './SideDrawer'

interface Props {
  /** Dono da foto ou, com `clubId`, do escudo. */
  personId?: string | null
  clubId?: string | null
  name: string
  imageUrl: string | null | undefined
  /** Só o ícone, para listas. */
  compact?: boolean
}

/** Botão de denunciar uma foto ou um escudo. Some quando não há imagem ou quando a foto é da própria pessoa. */
export function ReportImage({ personId = null, clubId = null, name, imageUrl, compact }: Props) {
  const myId = useGet<Me>('/api/me').data?.personId
  const { run, pending } = useAction()
  const [isOpen, setIsOpen] = useState(false)
  const [reason, setReason] = useState<ImageReportReason | null>(null)
  if (!imageUrl || (!personId && !clubId) || (personId && personId === myId)) return null
  const image = clubId ? 'escudo' : 'foto'
  const open = () => { setReason(null); setIsOpen(true) }
  return (
    <>
      {compact
        ? <IconButton size="small" icon={<TemplateIcon name="warning" size="small" />} label={`Denunciar ${image} de ${name}`} showLabelAsTitle onClick={open} />
        : <div><Button size="small" variant="text" textColor="text.secondary" aria-label={`Denunciar ${image} de ${name}`} onClick={open}>Denunciar {image}</Button></div>}
      {isOpen && (
        <FormDrawer
          title={`Denunciar ${image}`} submitLabel="Denunciar" pending={pending} disabled={!reason} onClose={() => setIsOpen(false)}
          onSubmit={() => void run(() => api.post('/api/image-reports', { personId: clubId ? null : personId, clubId, reason }), 'Denúncia enviada. Obrigado por avisar.').then((ok) => ok && setIsOpen(false))}
        >
          <Typography>Conte o que há de errado com {clubId ? 'o escudo do clube' : 'a foto de'} {name}.</Typography>
          <Select
            label="Motivo" required value={reason} onChange={(value) => setReason(value as ImageReportReason | null)}
            options={Object.entries(reportReasonLabel).map(([value, label]) => ({ value, label }))}
          />
          <Typography fontSize={14} textColor="text.secondary">
            Sua denúncia é secreta: seu nome não aparece para ninguém. {clubId ? 'O administrador do sistema' : 'A diretoria do clube ou o administrador do sistema'} vai analisar, e a imagem continua aparecendo até lá.
          </Typography>
        </FormDrawer>
      )}
    </>
  )
}
