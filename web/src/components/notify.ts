import { createContext, useContext } from 'react'

export type Notify = (severity: 'success' | 'error', message: string) => void

export const NotifyContext = createContext<Notify>(() => undefined)

/** Aviso rápido no canto da tela. */
export const useNotify = () => useContext(NotifyContext)

/** Copia um texto e avisa. `name` diz o que foi copiado. */
export function useCopy() {
  const notify = useNotify()
  return async (name: string, value: string) => {
    try {
      await navigator.clipboard.writeText(value)
      notify('success', `${name} copiado.`)
    } catch {
      // Sem permissão ou fora de HTTPS, o navegador não deixa copiar.
      notify('error', 'Não foi possível copiar. Selecione o texto e copie.')
    }
  }
}
