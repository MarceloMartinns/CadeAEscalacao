import { TesseraProvider } from '@tessera-ts/assets'
import { useCallback, useMemo, useState, type ReactNode } from 'react'
import { BrandContext, clubBrand, siteBrand } from './brand'
import { createDefaults, createTheme } from './tessera'

const STORAGE_KEY = 'cores-do-clube'

/** Tema do Tessera com as cores do clube aberto ou, fora dos clubes, com as do site. */
export function BrandProvider({ children }: { children: ReactNode }) {
  // Guardado na aba do navegador para a tela de um clube não piscar em verde ao ser recarregada.
  const [key, setKey] = useState(() => sessionStorage.getItem(STORAGE_KEY) ?? '')

  const setColors = useCallback((colors: string[] | null) => {
    const next = colors?.join(',') ?? ''
    sessionStorage.setItem(STORAGE_KEY, next)
    setKey(next)
  }, [])

  const { theme, defaults, brand } = useMemo(() => {
    const brand = key ? clubBrand(key.split(',')) : siteBrand
    return { brand, theme: createTheme(brand), defaults: createDefaults(brand) }
  }, [key])
  const state = useMemo(() => ({ brand, setColors }), [brand, setColors])

  return (
    <BrandContext value={state}>
      <TesseraProvider theme={theme} defaults={defaults}>{children}</TesseraProvider>
    </BrandContext>
  )
}
