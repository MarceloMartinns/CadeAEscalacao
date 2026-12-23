import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { createQueryClient } from './api/queryClient'
import './index.css'
import { registerServiceWorker } from './lib/push'
import { Root } from './Root'

registerServiceWorker()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <Root client={createQueryClient()} />
  </StrictMode>,
)
