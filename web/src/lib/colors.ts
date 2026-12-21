import type { ColorSwatch } from '@tessera-ts/assets'

/** Cores prontas para clubes e times. No seletor também dá para escolher qualquer outra. */
export const colorSwatches: ColorSwatch[] = [
  ['#B91C1C', 'Vermelho'], ['#7F1D1D', 'Vinho'], ['#C2410C', 'Laranja'], ['#FACC15', 'Amarelo'], ['#CA8A04', 'Dourado'],
  ['#15803D', 'Verde'], ['#166534', 'Verde-escuro'], ['#0F766E', 'Verde-água'], ['#38BDF8', 'Azul-claro'], ['#1D4ED8', 'Azul'],
  ['#1E3A8A', 'Azul-marinho'], ['#6D28D9', 'Roxo'], ['#DB2777', 'Rosa'], ['#78350F', 'Marrom'], ['#111111', 'Preto'],
  ['#6B7280', 'Cinza'], ['#F3F4F6', 'Branco'],
].map(([color, label]) => ({ color, label }))
