import { Button, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import type { ChampionshipSettings, GameDayDetails } from '../../api/types'
import { useCopy } from '../../components/notify'
import { SideDrawer } from '../../components/SideDrawer'
import { gameMessage } from '../../lib/gameMessage'

/** No computador de quem desenvolve, o endereço não abre no celular dos outros. */
const isPublicSite = () => !['localhost', '127.0.0.1'].includes(location.hostname)

/** Mensagem pronta do jogo. O WhatsApp abre com o texto, e a pessoa escolhe para quem mandar. */
export function ShareGameDrawer({ day, settings, onClose }: { day: GameDayDetails; settings: ChampionshipSettings; onClose: () => void }) {
  const copy = useCopy()
  const [text, setText] = useState(() => gameMessage({ day, settings, link: isPublicSite() ? `${location.origin}/jogos/${day.id}` : null }))
  return (
    <SideDrawer
      title="Enviar no WhatsApp" onClose={onClose}
      footer={(
        <>
          <Button variant="text" onClick={onClose}>Voltar</Button>
          <Button variant="outlined" disabled={!text.trim()} onClick={() => void copy('Texto', text)}>Copiar texto</Button>
          <Button disabled={!text.trim()} onClick={() => window.open(`https://wa.me/?text=${encodeURIComponent(text)}`, '_blank', 'noopener')}>Abrir WhatsApp</Button>
        </>
      )}
    >
      <Typography textColor="text.secondary">Confira e mude o que quiser. No WhatsApp, você escolhe o grupo ou a pessoa antes de enviar.</Typography>
      <TextField label="Mensagem" multiline minRows={8} maxRows={24} value={text} onChange={setText} helperText="O que está entre asteriscos fica em negrito no WhatsApp." />
    </SideDrawer>
  )
}
