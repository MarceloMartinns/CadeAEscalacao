import { getContrastRatio } from '@mui/material/styles'
import { createContext, useContext } from 'react'

/** Cores da identidade: as do site ou as do clube aberto. Todos os pares de texto e fundo têm contraste AA. */
export interface Brand {
  /** Botões, abas e links. Texto branco por cima. */
  main: string
  dark: string
  /** Fundos claros: `soft` nos ícones e avatares, `light` ao passar o mouse. */
  soft: string
  light: string
  border: string
  surface: { page: string; soft: string; line: string; text: string; muted: string }
  /** Fundos bem escuros do histórico e do gráfico de atributos, e a linha do gráfico. */
  night: { base: string; band: string; day: string; line: string }
  /** Topo das telas. `stripes` são as outras cores do clube, numa faixa embaixo. */
  hero: { background: string; text: string; subtitle: string; stripes: string[] }
}

/** Verde do gramado, usado fora dos clubes. */
export const siteBrand: Brand = {
  main: '#166534',
  dark: '#14532D',
  soft: '#DCFCE7',
  light: '#F0FDF4',
  border: '#86EFAC',
  surface: { page: '#EDF2EE', soft: '#F6F9F7', line: '#DDE5DF', text: '#14231A', muted: '#4B5F52' },
  night: { base: '#14231A', band: '#2F4638', day: '#0F2A1B', line: '#4ADE80' },
  hero: { background: '#14532D', text: '#FFFFFF', subtitle: '#DCFCE7', stripes: [] },
}

const WHITE = '#FFFFFF'
const BLACK = '#000000'

/** Mistura duas cores #RRGGBB. `amount` é quanto entra da segunda (0 a 1). */
function mix(from: string, to: string, amount: number) {
  const channel = (color: string, at: number) => parseInt(color.slice(at, at + 2), 16)
  const parts = [1, 3, 5].map((at) => Math.round(channel(from, at) * (1 - amount) + channel(to, at) * amount))
  return `#${parts.map((part) => part.toString(16).padStart(2, '0')).join('').toUpperCase()}`
}

/** Aproxima a cor de `target` só até ela ter o contraste pedido com `background`. */
function reach(color: string, target: string, background: string, ratio: number) {
  let amount = 0
  while (amount < 1 && getContrastRatio(mix(color, target, amount), background) < ratio) amount = Math.min(amount + 0.05, 1)
  return mix(color, target, amount)
}

/** A cor, escurecida só o bastante para ser lida como texto sobre o branco. */
export const inkOf = (color: string) => reach(color, BLACK, WHITE, 4.5)

/** Preto ou branco: o que se lê melhor sobre a cor. */
export const readableOn = (color: string) => (getContrastRatio(WHITE, color) >= 4.5 ? WHITE : BLACK)

/**
 * Tema a partir das cores do clube. O topo usa a cor principal como ela é. Botões e links usam a primeira cor
 * que dá para ler sobre o branco, escurecida se preciso: um clube amarelo e preto fica com botões pretos.
 */
export function clubBrand(colors: string[]): Brand {
  const [primary, ...stripes] = colors
  const main = reach(colors.find((color) => getContrastRatio(color, WHITE) >= 3) ?? primary, BLACK, WHITE, 5.8)
  const tint = (base: string, amount: number) => mix(base, main, amount)
  const base = tint('#16181C', 0.08)
  const heroText = readableOn(primary)
  return {
    main,
    dark: mix(main, BLACK, 0.25),
    soft: tint(WHITE, 0.13),
    light: tint(WHITE, 0.05),
    border: tint(WHITE, 0.45),
    surface: { page: tint('#F2F3F5', 0.03), soft: tint('#F9FAFB', 0.02), line: tint('#E1E4E8', 0.04), text: base, muted: tint('#4B5563', 0.08) },
    night: { base, band: tint('#3A3F47', 0.15), day: tint('#101216', 0.15), line: reach(primary, WHITE, base, 6) },
    hero: { background: primary, text: heroText, subtitle: heroText, stripes },
  }
}

interface BrandState {
  brand: Brand
  /** Cores do clube aberto; `null` volta às do site. */
  setColors: (colors: string[] | null) => void
}

export const BrandContext = createContext<BrandState>({ brand: siteBrand, setColors: () => undefined })

/** Cores da identidade em uso na tela. */
export const useBrand = () => useContext(BrandContext).brand
