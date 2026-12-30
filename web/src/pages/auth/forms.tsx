import Stack from '@mui/material/Stack'
import { useQueryClient } from '@tanstack/react-query'
import { Button, Checkbox, Divider, Link, TextField, Typography } from '@tessera-ts/assets'
import { ForgotPasswordForm, LoginForm, ResetPasswordForm } from '@tessera-ts/templates'
import { useState } from 'react'
import { useLocation, useNavigate, useSearchParams } from 'react-router'
import { api, ApiError, useGet } from '../../api/client'
import { PRIVACY } from '../privacy/PrivacyPage'

const PASSWORD_RULES = [{ label: 'Pelo menos 8 caracteres', test: (password: string) => password.length >= 8 }]

/** Envia um formulário de conta: o erro aparece no próprio formulário. */
function useAuthSubmit() {
  const client = useQueryClient()
  const [error, setError] = useState<string>()
  const [pending, setPending] = useState(false)
  async function submit(action: () => Promise<unknown>, done: () => void) {
    setPending(true)
    setError(undefined)
    try {
      await action()
      client.clear()
      done()
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : 'Algo deu errado. Tente de novo.')
    } finally {
      setPending(false)
    }
  }
  return { submit, error, pending }
}

/** Só aparece quando a API tem as credenciais do Google. */
function GoogleButton() {
  const providers = useGet<{ google: boolean }>('/api/auth/providers').data
  if (!providers?.google) return null
  return (
    <Stack spacing={2} sx={{ pt: 2 }}>
      <Divider>ou</Divider>
      <Button variant="outlined" fullWidth onClick={() => location.assign('/api/auth/google')}>Continuar com o Google</Button>
      {/* Quem entra pela primeira vez com o Google cria a conta aqui, sem passar pelo cadastro. */}
      <Typography fontSize={13} textColor="text.secondary">Ao criar a conta com o Google, você aceita a <Link href={PRIVACY} target="_blank">Política de privacidade</Link>.</Typography>
    </Stack>
  )
}

export function SignIn() {
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const { submit, error, pending } = useAuthSubmit()
  return (
    <>
      <LoginForm
        title="Entrar"
        username={{ label: 'E-mail', inputMode: 'email', autoComplete: 'email' }}
        rememberMe={{ label: 'Manter conectado' }}
        submitButton={{ children: pending ? 'Entrando…' : 'Entrar', disabled: pending }}
        forgotPasswordLink={{ children: 'Esqueci minha senha', href: '/esqueci-senha' }}
        errorMessage={error ?? (params.get('erro') === 'google' ? 'Não foi possível entrar com o Google. Tente de novo.' : undefined)}
        onSubmit={({ username, password, remember }) =>
          void submit(() => api.post('/api/auth/login', { email: username, password, remember }), () => navigate('/'))}
      />
      <GoogleButton />
      <Stack sx={{ pt: 2 }}>
        <Button variant="text" onClick={() => navigate('/cadastro')}>Criar uma conta</Button>
      </Stack>
    </>
  )
}

export function SignUp() {
  const navigate = useNavigate()
  const { submit, error, pending } = useAuthSubmit()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [acceptedPrivacy, setAcceptedPrivacy] = useState(false)
  return (
    <form
      onSubmit={(event) => {
        event.preventDefault()
        void submit(() => api.post('/api/auth/register', { email, password, acceptedPrivacy }), () => navigate('/'))
      }}
    >
      <Stack spacing={2}>
        <Typography component="h1" fontSize={24} fontWeight={700}>Criar conta</Typography>
        <Typography fontSize={14} textColor="text.secondary">Depois você informa seus dados de jogador.</Typography>
        <TextField label="E-mail" type="email" autoComplete="email" required value={email} onChange={setEmail} />
        <TextField
          label="Senha" type="password" autoComplete="new-password" required value={password} onChange={setPassword}
          helperText="Pelo menos 8 caracteres."
        />
        <Stack sx={{ gap: 0.5, alignItems: 'flex-start' }}>
          <Checkbox label="Li e aceito a política de privacidade" required checked={acceptedPrivacy} onChange={setAcceptedPrivacy} />
          <Link href={PRIVACY} target="_blank" fontSize={14} aria-label="Ler a política de privacidade, em outra aba">Ler a política de privacidade</Link>
        </Stack>
        {error && <Typography textColor="error.main" fontSize={14}><span role="alert">{error}</span></Typography>}
        <Button type="submit" fullWidth disabled={pending || password.length < 8 || !acceptedPrivacy}>{pending ? 'Criando…' : 'Criar conta'}</Button>
      </Stack>
      <GoogleButton />
      <Stack sx={{ pt: 2 }}>
        <Button variant="text" onClick={() => navigate('/entrar')}>Já tenho conta</Button>
      </Stack>
    </form>
  )
}

export function ForgotPassword() {
  const { submit, error, pending } = useAuthSubmit()
  const [sentTo, setSentTo] = useState<string>()
  return (
    <ForgotPasswordForm
      title="Esqueci minha senha"
      submitting={pending}
      errorMessage={error}
      sent={sentTo !== undefined}
      sentTo={sentTo}
      sentMessage="Se houver uma conta com este e-mail, o link para criar uma nova senha chega em instantes."
      footerLink={{ children: 'Voltar para a entrada', href: '/entrar' }}
      onSubmit={(email) => void submit(() => api.post('/api/auth/forgot-password', { email }), () => setSentTo(email))}
    />
  )
}

/** O e-mail e o código vêm depois do `#`, que o navegador não envia a servidores nem grava em logs. */
export function ResetPassword() {
  const navigate = useNavigate()
  const values = new URLSearchParams(useLocation().hash.slice(1))
  const { submit, error, pending } = useAuthSubmit()
  return (
    <ResetPasswordForm
      title="Criar nova senha"
      rules={PASSWORD_RULES}
      submitting={pending}
      errorMessage={error}
      footerLink={{ children: 'Pedir outro link', href: '/esqueci-senha' }}
      onSubmit={(password) =>
        void submit(
          () => api.post('/api/auth/reset-password', { email: values.get('email') ?? '', token: values.get('token') ?? '', password }),
          () => navigate('/entrar'),
        )}
    />
  )
}
