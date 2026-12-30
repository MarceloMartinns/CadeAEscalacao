import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { useQueryClient } from '@tanstack/react-query'
import { Alert, Button, Link, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction, useGet } from '../../api/client'
import type { AccountDeletion } from '../../api/types'
import { Async } from '../../components/Async'
import { Section } from '../../components/Section'
import { FormDrawer } from '../../components/SideDrawer'
import { forgetPush } from '../../lib/push'
import { PRIVACY } from './PrivacyPage'

const CONFIRM_WORD = 'EXCLUIR'

/** Seção do Meu cadastro com os direitos da pessoa sobre os próprios dados. */
export function MyData() {
  const { run, pending } = useAction()
  return (
    <Section title="Meus dados" icon="file" description="Seus dados são seus: baixe uma cópia ou exclua a conta quando quiser.">
      <Stack sx={{ gap: 2, alignItems: 'flex-start' }}>
        <Typography textColor="text.secondary">
          A cópia é um arquivo com sua conta, cadastro, clubes, jogos, mensagens e pagamentos. Ele abre em qualquer editor de texto.
        </Typography>
        <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>
          <Button variant="outlined" disabled={pending} onClick={() => void run(() => api.download('/api/me/export', 'meus-dados.json'), 'Arquivo baixado.')}>Baixar meus dados</Button>
          <DeleteAccountButton />
        </Stack>
        <Link href={PRIVACY}>Política de privacidade</Link>
      </Stack>
    </Section>
  )
}

export function DeleteAccountButton() {
  const [open, setOpen] = useState(false)
  return (
    <>
      <Button variant="text" textColor="error.main" aria-haspopup="dialog" onClick={() => setOpen(true)}>Excluir minha conta</Button>
      {open && <DeleteAccountDrawer onClose={() => setOpen(false)} />}
    </>
  )
}

function DeleteAccountDrawer({ onClose }: { onClose: () => void }) {
  const info = useGet<AccountDeletion>('/api/me/deletion')
  const { run, pending } = useAction()
  const client = useQueryClient()
  const navigate = useNavigate()
  const [answer, setAnswer] = useState('')
  const hasPassword = info.data?.hasPassword ?? true
  const isBlocked = !info.data || info.data.clubsToHandOver.length > 0
  const isConfirmed = hasPassword ? answer !== '' : answer.trim().toUpperCase() === CONFIRM_WORD

  const submit = () => void run(async () => {
    await api.post('/api/me/deletion', { password: hasPassword ? answer : null })
    // A conta já não existe: falta só o navegador deixar de esperar avisos.
    await forgetPush().catch(() => undefined)
  }, 'Conta excluída.').then((ok) => {
    if (!ok) return
    client.clear()
    navigate('/entrar')
  })

  return (
    <FormDrawer title="Excluir minha conta" submitLabel="Excluir conta" danger pending={pending} disabled={isBlocked || !isConfirmed} onClose={onClose} onSubmit={submit}>
      <Async query={info}>
        {({ clubsToHandOver, clubsLeftAlone, tournamentsLeftAlone }) => clubsToHandOver.length > 0
          ? (
            <Alert role="status" severity="warning" title="Antes, passe a presidência">
              Você é presidente de {clubsToHandOver.join(', ')}. Na aba Membros do clube, passe a presidência para outra pessoa ou exclua o clube. Depois, volte aqui.
            </Alert>
          )
          : (
            <>
              <Alert role="status" severity="warning" title="Não dá para desfazer">Se quiser guardar uma cópia, volte e clique antes em Baixar meus dados.</Alert>
              <Consequences title="O que será apagado" items={['Seu e-mail, senha e cadastro.', 'Sua foto e os avisos no celular.', 'O que você escreveu na Resenha.', 'Sua participação nos clubes e nas listas abertas.']} />
              <Consequences title="O que continua, com o nome “Jogador removido”" items={['Os resultados dos jogos, para não mudar a classificação.', 'Os valores registrados no caixa do clube.']} />
              {clubsLeftAlone.length > 0 && <Consequences title="Clubes que ficarão sem ninguém com acesso" items={clubsLeftAlone} />}
              {tournamentsLeftAlone.length > 0 && <Consequences title="Campeonatos que ficarão sem organizador" items={tournamentsLeftAlone} />}
              {hasPassword
                ? <TextField label="Sua senha" type="password" autoComplete="current-password" required value={answer} onChange={setAnswer} helperText="Para confirmar que é você." />
                : <TextField label={`Escreva ${CONFIRM_WORD} para confirmar`} autoComplete="off" required value={answer} onChange={setAnswer} />}
            </>
          )}
      </Async>
    </FormDrawer>
  )
}

function Consequences({ title, items }: { title: string; items: string[] }) {
  return (
    <Box>
      <Typography component="h3" fontWeight={700}>{title}</Typography>
      <Box component="ul" sx={{ m: 0, mt: 0.5, pl: 3, display: 'grid', gap: 0.5 }}>{items.map((item) => <li key={item}>{item}</li>)}</Box>
    </Box>
  )
}
