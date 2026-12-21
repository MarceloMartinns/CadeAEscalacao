import { createContext, useContext } from 'react'

export type Notify = (severity: 'success' | 'error', message: string) => void

export const NotifyContext = createContext<Notify>(() => undefined)

/** Aviso rápido no canto da tela. */
export const useNotify = () => useContext(NotifyContext)
