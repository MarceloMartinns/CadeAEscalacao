import Box from '@mui/material/Box'
import { Alert, Button } from '@tessera-ts/assets'
import { Component, type ReactNode } from 'react'

/** Sem isto, um erro em qualquer componente apaga o site inteiro e deixa a tela branca. */
export class ErrorBoundary extends Component<{ children: ReactNode }, { hasError: boolean }> {
  state = { hasError: false }

  static getDerivedStateFromError() {
    return { hasError: true }
  }

  render() {
    if (!this.state.hasError) return this.props.children
    return (
      <Box component="main" sx={{ maxWidth: 560, mx: 'auto', p: 3, pt: 10 }}>
        <Alert severity="error" title="Não deu para mostrar esta tela" action={<Button size="small" onClick={() => location.reload()}>Recarregar</Button>}>
          O sistema pode ter sido atualizado com a página aberta. Recarregue para continuar.
        </Alert>
        {/* Link comum de propósito: abre o site do zero. */}
        <Box component="a" href="/" sx={{ display: 'inline-block', mt: 2, color: 'primary.main' }}>Ir para o Início</Box>
      </Box>
    )
  }
}
