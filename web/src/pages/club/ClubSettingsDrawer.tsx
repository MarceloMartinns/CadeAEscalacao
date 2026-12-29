import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, Divider, Switch, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api, useAction } from '../../api/client'
import type { ClubDetails, ClubSection } from '../../api/types'
import { FormDrawer, SideDrawer } from '../../components/SideDrawer'

const sections: { section: ClubSection; label: string; description: string }[] = [
  { section: 'Forum', label: 'Resenha', description: 'Tópicos e enquetes dos membros.' },
  { section: 'Bets', label: 'Bets', description: 'Palpites com pontos nos amistosos e campeonatos.' },
  { section: 'Records', label: 'Recordes', description: 'As melhores marcas do clube.' },
]

interface Props { club: ClubDetails; onClose: () => void }

/** Configurações do clube, para a diretoria: abas opcionais e, só para o presidente, a exclusão. */
export function ClubSettingsDrawer({ club, onClose }: Props) {
  const { run, pending } = useAction()
  const [isDeleting, setIsDeleting] = useState(false)
  if (isDeleting) return <DeleteClub club={club} onClose={() => setIsDeleting(false)} />

  return (
    <SideDrawer title="Configurações do clube" onClose={onClose} footer={<Button variant="text" onClick={onClose}>Fechar</Button>}>
      <Box component="section">
        <Typography component="h3" fontSize={16} fontWeight={700}>Abas do clube</Typography>
        <Typography fontSize={14} textColor="text.secondary">Desligar esconde a aba para todos. Nada é apagado: ao ligar de novo, tudo volta como estava.</Typography>
        <Stack spacing={2} sx={{ mt: 2 }}>
          {sections.map(({ section, label, description }) => (
            <Box key={section}>
              <Switch
                label={label} checked={!club.hiddenSections.includes(section)} disabled={pending}
                onChange={(enabled) => void run(() => api.put(`/api/clubs/${club.id}/sections/${section}`, { enabled }), enabled ? `A aba ${label} está ligada.` : `A aba ${label} está desligada.`)}
              />
              <Box sx={{ pl: 6 }}><Typography fontSize={14} textColor="text.secondary">{description}</Typography></Box>
            </Box>
          ))}
        </Stack>
      </Box>
      {club.myRole === 'President' && (
        <>
          <Divider />
          <Box component="section">
            <Typography component="h3" fontSize={16} fontWeight={700}>Excluir clube</Typography>
            <Typography fontSize={14} textColor="text.secondary">Apaga o clube e tudo o que é dele, para todos os membros. Só o presidente pode.</Typography>
            <Box sx={{ mt: 1.5 }}><Button variant="outlined" textColor="error.main" borderColor="error.main" onClick={() => setIsDeleting(true)}>Excluir clube</Button></Box>
          </Box>
        </>
      )}
    </SideDrawer>
  )
}

/** Só exclui depois que a pessoa digita o nome do clube. */
function DeleteClub({ club, onClose }: Props) {
  const navigate = useNavigate()
  const { run, pending } = useAction()
  const [text, setText] = useState('')
  const { name } = club.profile
  return (
    <FormDrawer
      danger title="Excluir clube" submitLabel="Excluir para sempre" pending={pending} disabled={text.trim() !== name.trim()} onClose={onClose}
      onSubmit={() => void run(async () => {
        await api.delete(`/api/clubs/${club.id}`)
        navigate('/clubes')
      }, 'Clube excluído.')}
    >
      <Typography>Membros, campeonatos, jogos, classificações, pagamentos, resenha, bets e recordes do clube serão apagados para todos. Não dá para desfazer.</Typography>
      <TextField label={`Digite "${name}" para confirmar`} autoComplete="off" value={text} onChange={setText} />
    </FormDrawer>
  )
}
