import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Link, Typography } from '@tessera-ts/assets'
import { useGet } from '../../api/client'
import type { PrivacyInfo } from '../../api/types'
import { Async } from '../../components/Async'
import { formatDate } from '../../lib/format'
import { policy } from './policy'

export const PRIVACY = '/privacidade'

/** Política de privacidade. Abre sem login, porque a pessoa precisa ler antes de criar a conta. */
export function PrivacyPage() {
  const info = useGet<PrivacyInfo>('/api/privacy')
  return (
    <Stack component="article" sx={{ gap: 3 }}>
      <Box>
        <Typography component="h1" fontSize={24} fontWeight={700}>Política de privacidade</Typography>
        <Async query={info}>
          {({ version }) => <Typography fontSize={14} textColor="text.secondary">Versão de {formatDate(version)}</Typography>}
        </Async>
      </Box>
      {policy.map(({ title, paragraphs = [], items }) => (
        <Stack component="section" key={title} sx={{ gap: 1 }}>
          <Typography component="h2" fontSize={18} fontWeight={700}>{title}</Typography>
          {paragraphs.map((text) => <Typography key={text}>{text}</Typography>)}
          {items && <Box component="ul" sx={{ m: 0, pl: 3, display: 'grid', gap: 0.75, lineHeight: 1.5 }}>{items.map((item) => <li key={item}>{item}</li>)}</Box>}
        </Stack>
      ))}
      {info.data && (
        <Stack component="section" sx={{ gap: 1 }}>
          <Typography component="h2" fontSize={18} fontWeight={700}>Quem responde pelo sistema</Typography>
          <Typography>{info.data.controller ?? 'O responsável ainda não foi informado.'}</Typography>
          {info.data.contact && <Typography>Contato: {info.data.contact}</Typography>}
        </Stack>
      )}
      <Box><Link href="/">Voltar para o sistema</Link></Box>
    </Stack>
  )
}
