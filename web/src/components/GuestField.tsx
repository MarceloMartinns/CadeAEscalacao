import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, TextField } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction } from '../api/client'

interface Props {
  clubId: string
  /** Chamada com o id, para já deixar a pessoa marcada. */
  onCreated: (personId: string) => void
}

/**
 * Cria um jogador sem conta no clube, para quem ainda não está no sistema. Só a diretoria pode.
 * Ao entrar no clube, a pessoa já entra no elenco dos campeonatos como suplente esporádico.
 */
export function GuestField({ clubId, onCreated }: Props) {
  const { run, pending } = useAction()
  const [name, setName] = useState('')
  const nickname = name.trim()

  const add = () => {
    if (!nickname || pending) return
    let id = ''
    void run(async () => {
      id = (await api.post<{ id: string }>(`/api/clubs/${clubId}/members`, { name: nickname })).id
    }, `${nickname} entrou no clube, sem conta.`).then((ok) => {
      if (!ok) return
      setName('')
      onCreated(id)
    })
  }

  return (
    <Stack direction="row" sx={{ gap: 1, alignItems: 'flex-start' }}>
      <TextField
        label="Jogador sem conta" value={name} onChange={setName} maxLength={40} fullWidth
        helperText="Não está na lista? Digite o apelido para criar. Se a pessoa criar uma conta depois, você liga os dois registros."
        // Enter cria o jogador em vez de enviar o painel.
        onKeyDown={(event) => { if (event.key === 'Enter') { event.preventDefault(); add() } }}
      />
      <Box sx={{ mt: 1, flexShrink: 0 }}><Button variant="outlined" disabled={!nickname || pending} onClick={add}>Criar</Button></Box>
    </Stack>
  )
}
