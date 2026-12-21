import Stack from '@mui/material/Stack'
import { Button, Modal } from '@tessera-ts/assets'
import type { ReactNode } from 'react'

interface FormModalProps {
  title: string
  submitLabel: string
  pending: boolean
  disabled?: boolean
  danger?: boolean
  onClose: () => void
  onSubmit: () => void
  children: ReactNode
}

/** Formulário ou confirmação em modal. Monte só quando estiver aberto: assim ele começa sempre limpo. */
export function FormModal({ title, submitLabel, pending, disabled, danger, onClose, onSubmit, children }: FormModalProps) {
  return (
    <Modal open title={title} onClose={onClose} width={520}>
      <form
        onSubmit={(event) => {
          event.preventDefault()
          onSubmit()
        }}
      >
        <Stack spacing={2} sx={{ pt: 1 }}>
          {children}
          <Stack direction="row" spacing={1} sx={{ justifyContent: 'flex-end', pt: 1 }}>
            <Button variant="text" onClick={onClose}>Voltar</Button>
            <Button type="submit" disabled={pending || disabled} {...(danger ? { backgroundColor: '#B91C1C', hover: { backgroundColor: '#991B1B' } } : {})}>
              {pending ? 'Aguarde…' : submitLabel}
            </Button>
          </Stack>
        </Stack>
      </form>
    </Modal>
  )
}
