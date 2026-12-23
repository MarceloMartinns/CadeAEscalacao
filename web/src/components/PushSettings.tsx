import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, Card, Switch, Typography } from '@tessera-ts/assets'
import { TemplateIcon } from '@tessera-ts/templates'
import { useEffect, useState } from 'react'
import { api, useAction, useGet } from '../api/client'
import type { NotificationSettings } from '../api/types'
import { notificationLabel } from '../lib/labels'
import { currentSubscription, disablePush, enablePush, pushPermission, pushSupport } from '../lib/push'
import { useNotify } from './notify'
import { Section } from './Section'

const DISMISSED = 'avisos-dispensados'
const IPHONE_HINT = 'No iPhone, os avisos só funcionam com o app instalado: no Safari, toque em Compartilhar e depois em Adicionar à Tela de Início. Depois, abra o app pelo ícone e ative os avisos.'

/**
 * Situação dos avisos neste aparelho e as ações de ligar e desligar.
 * @param always Consulta a API mesmo num navegador sem avisos (a seção do cadastro mostra os assuntos assim mesmo).
 */
function usePushDevice(always: boolean) {
  const support = pushSupport()
  const settings = useGet<NotificationSettings>(always || support !== 'unsupported' ? '/api/notifications' : null)
  const { run, pending } = useAction()
  const notify = useNotify()
  const [permission, setPermission] = useState(pushPermission)
  // Nulo enquanto o navegador responde se este aparelho já está inscrito.
  const [subscribed, setSubscribed] = useState<boolean | null>(support === 'supported' ? null : false)

  useEffect(() => {
    if (support !== 'supported') return
    let active = true
    void currentSubscription().then((subscription) => { if (active) setSubscribed(subscription !== null) }).catch(() => active && setSubscribed(false))
    return () => { active = false }
  }, [support])

  const publicKey = settings.data?.publicKey ?? null

  const enable = () => publicKey && void run(async () => {
    const answer = await enablePush(publicKey)
    setPermission(answer)
    if (answer === 'denied') throw new Error('bloqueado')
    setSubscribed(answer === 'granted')
    if (answer === 'granted') notify('success', 'Avisos ativados neste aparelho.')
  }).then((ok) => {
    if (!ok && pushPermission() === 'denied') notify('error', 'Os avisos foram bloqueados neste navegador. Para ativar, libere as notificações nas configurações do site.')
  })

  const disable = () => void run(async () => {
    await disablePush()
    setSubscribed(false)
  }, 'Avisos desativados neste aparelho.')

  return { settings, support, permission, subscribed, publicKey, pending, enable, disable }
}

/** Cartão do Início que convida a ativar os avisos. A pergunta do navegador só aparece quando a pessoa clica. */
export function PushCard() {
  const { support, permission, subscribed, publicKey, pending, enable } = usePushDevice(false)
  const [dismissed, setDismissed] = useState(() => localStorage.getItem(DISMISSED) === '1')
  const dismiss = () => {
    localStorage.setItem(DISMISSED, '1')
    setDismissed(true)
  }

  if (!publicKey || dismissed || support === 'unsupported' || subscribed !== false || permission === 'denied') return null
  return (
    <Box sx={{ mb: 2.5 }}>
      <Card padding={20} borderRadius={16}>
        <Stack direction={{ xs: 'column', sm: 'row' }} sx={{ gap: 2, alignItems: { sm: 'center' } }}>
          <Box sx={{ display: 'flex', color: 'primary.main', fontSize: 32 }} aria-hidden><TemplateIcon name="bell" size="inherit" /></Box>
          <Box sx={{ flex: 1, minWidth: 0 }}>
            <Typography component="h2" fontWeight={700}>Receber avisos no celular</Typography>
            <Typography fontSize={14} textColor="text.secondary">
              {support === 'install-first' ? IPHONE_HINT : 'Saiba na hora quando a lista do jogo abrir, quando chegar um convite de clube e quando a votação começar.'}
            </Typography>
          </Box>
          <Stack direction="row" sx={{ gap: 1, flexShrink: 0 }}>
            <Button variant="text" onClick={dismiss}>Agora não</Button>
            {support === 'supported' && <Button disabled={pending} onClick={enable}>Ativar</Button>}
          </Stack>
        </Stack>
      </Card>
    </Box>
  )
}

/** Seção do Meu cadastro: liga e desliga os avisos neste aparelho e escolhe os assuntos. */
export function PushSettings() {
  const { settings, support, permission, subscribed, publicKey, pending, enable, disable } = usePushDevice(true)
  const { run, pending: saving } = useAction()
  if (!settings.data) return null

  let device: string
  if (!publicKey) device = 'Os avisos ainda não estão disponíveis neste servidor.'
  else if (support === 'install-first') device = IPHONE_HINT
  else if (support === 'unsupported') device = 'Este navegador não recebe avisos.'
  else if (permission === 'denied') device = 'Os avisos estão bloqueados neste navegador. Para ativar, libere as notificações nas configurações do site.'
  else device = subscribed ? 'Este aparelho recebe avisos.' : 'Este aparelho ainda não recebe avisos.'
  const canToggle = Boolean(publicKey) && support === 'supported' && permission !== 'denied' && subscribed !== null

  return (
    <Section
      title="Avisos no celular" icon="bell" description="Os assuntos valem para todos os seus aparelhos."
      actions={canToggle && (subscribed
        ? <Button variant="outlined" disabled={pending} onClick={disable}>Desativar neste aparelho</Button>
        : <Button disabled={pending} onClick={enable}>Ativar neste aparelho</Button>)}
    >
      <Stack spacing={2}>
        <Typography textColor="text.secondary">{device}</Typography>
        {settings.data.preferences.map(({ kind, enabled }) => (
          <Box key={kind}>
            <Switch
              label={notificationLabel[kind].title} checked={enabled} disabled={saving}
              onChange={(checked) => void run(() => api.put(`/api/notifications/preferences/${kind}`, { enabled: checked }))}
            />
            <Box sx={{ pl: 6 }}><Typography fontSize={14} textColor="text.secondary">{notificationLabel[kind].description}</Typography></Box>
          </Box>
        ))}
      </Stack>
    </Section>
  )
}
