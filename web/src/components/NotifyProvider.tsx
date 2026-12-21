import Box from '@mui/material/Box'
import { Alert } from '@tessera-ts/assets'
import { useCallback, useState, type ReactNode } from 'react'
import { NotifyContext, type Notify } from './notify'

interface Notice { id: number; severity: 'success' | 'error'; message: string }

export function NotifyProvider({ children }: { children: ReactNode }) {
  const [notice, setNotice] = useState<Notice | null>(null)
  const notify = useCallback<Notify>((severity, message) => setNotice({ id: Date.now(), severity, message }), [])

  return (
    <NotifyContext value={notify}>
      {children}
      {/* Acima dos modais, para o erro de um formulário aparecer. */}
      <Box sx={{ position: 'fixed', bottom: 16, right: 16, left: { xs: 16, sm: 'auto' }, maxWidth: 440, zIndex: 1600 }}>
        {notice && (
          <Alert
            key={notice.id}
            severity={notice.severity}
            variant="filled"
            shadow
            role={notice.severity === 'error' ? 'alert' : 'status'}
            autoHideDuration={notice.severity === 'error' ? 8000 : 4000}
            onClose={() => setNotice(null)}
          >
            {notice.message}
          </Alert>
        )}
      </Box>
    </NotifyContext>
  )
}
