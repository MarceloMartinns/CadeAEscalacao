import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, Drawer } from '@tessera-ts/assets'
import type { ReactNode } from 'react'

interface SideDrawerProps {
  title: string
  onClose: () => void
  /** Botões, sempre à vista no fim do painel. */
  footer?: ReactNode
  /** Com ela, o painel inteiro é um formulário. */
  onSubmit?: () => void
  children: ReactNode
}

/**
 * Painel que abre pela direita. É o único do site: mudar a aparência aqui muda em todas as telas.
 * Monte só quando estiver aberto: assim ele começa sempre limpo.
 */
export function SideDrawer({ title, onClose, footer, onSubmit, children }: SideDrawerProps) {
  const body = (
    <>
      <Stack sx={{ gap: 2, p: 2, flex: 1 }}>{children}</Stack>
      {footer && (
        <Stack direction="row" sx={{ gap: 1, justifyContent: 'flex-end', px: 2, py: 1.5, position: 'sticky', bottom: 0, zIndex: 1, bgcolor: 'background.paper', borderTop: '1px solid', borderColor: 'divider' }}>
          {footer}
        </Stack>
      )}
    </>
  )
  const fullHeight = { display: 'flex', flexDirection: 'column', minHeight: '100%' } as const

  return (
    <Drawer open anchor="right" width="min(520px, 100vw)" padding={0} title={title} onClose={onClose}>
      {onSubmit ? (
        <Box
          component="form" sx={fullHeight}
          onSubmit={(event) => {
            event.preventDefault()
            // Um painel aberto de dentro de outro não envia os dois.
            event.stopPropagation()
            onSubmit()
          }}
        >
          {body}
        </Box>
      ) : <Box sx={fullHeight}>{body}</Box>}
    </Drawer>
  )
}

interface FormDrawerProps {
  title: string
  submitLabel: string
  pending: boolean
  disabled?: boolean
  /** Botão vermelho, para o que apaga ou não tem volta. */
  danger?: boolean
  onClose: () => void
  onSubmit: () => void
  children: ReactNode
}

/** Formulário ou confirmação no painel lateral, com "Voltar" e o botão de enviar. */
export function FormDrawer({ title, submitLabel, pending, disabled, danger, onClose, onSubmit, children }: FormDrawerProps) {
  return (
    <SideDrawer
      title={title} onClose={onClose} onSubmit={onSubmit}
      footer={(
        <>
          <Button variant="text" onClick={onClose}>Voltar</Button>
          <Button type="submit" disabled={pending || disabled} {...(danger ? { backgroundColor: '#B91C1C', hover: { backgroundColor: '#991B1B' } } : {})}>
            {pending ? 'Aguarde…' : submitLabel}
          </Button>
        </>
      )}
    >
      {children}
    </SideDrawer>
  )
}
