import { createTesseraTheme, type ComponentDefaults } from '@tessera-ts/assets'
import '@tessera-ts/templates'
import { siteBrand, type Brand } from './brand'

/** Fundo e texto de cada resultado nas tabelas. Todos com contraste AA. */
export const outcomeColor = {
  win: { backgroundColor: siteBrand.soft, textColor: siteBrand.dark },
  draw: { backgroundColor: '#FEF3C7', textColor: '#713F12' },
  loss: { backgroundColor: '#FDE2E7', textColor: '#7F1D2D' },
}

/** Cor de cada setor nas siglas das posições. Todas com contraste AA. */
export const lineColor = {
  defense: { backgroundColor: '#BAE6FD', textColor: '#0C4A6E' },
  midfield: { backgroundColor: '#15803D', textColor: '#FFFFFF' },
  attack: { backgroundColor: '#B91C1C', textColor: '#FFFFFF' },
} as const

/** Ouro, prata e bronze do pódio, na ordem dos lugares. O texto do cartão tem contraste AA em todo o degradê. */
export const medalColors = [
  { from: '#FBE58F', to: '#E9B93A', border: '#C9971C', text: '#3D2C00' },
  { from: '#F1F4F6', to: '#C3CBD2', border: '#9AA5AE', text: '#1F2A33' },
  { from: '#F0C9A4', to: '#D3935A', border: '#B0713A', text: '#3A1D06' },
]

/** Barras dos gráficos de craques e perebas. */
export const awardColor = { best: '#15803D', worst: '#C2410C' } as const

/** Cores por pessoa nos gráficos, distinguíveis por quem tem daltonismo. Use nesta ordem e sempre com legenda. */
export const seriesColors = ['#257DE0', '#F47230', '#00B894', '#F2A600', '#EE7FAC', '#6A4CE2']
export const otherColor = '#8A968E'

export const createTheme = ({ main, dark, soft, border, surface }: Brand) => createTesseraTheme({
  palette: {
    primary: { main, dark, light: border },
    secondary: { main: '#9A3412' },
    text: { primary: surface.text, secondary: surface.muted },
  },
  typography: { button: { textTransform: 'none' } },
  components: {
    // Títulos dos grupos nas listas com busca: o primeiro na cor do clube; os seguintes em cinza, depois de um divisor.
    MuiListSubheader: {
      styleOverrides: {
        root: {
          '.MuiAutocomplete-listbox [role="group"] > &': { backgroundColor: soft, color: dark, fontWeight: 700, lineHeight: '36px' },
          '.MuiAutocomplete-listbox [role="group"] + [role="group"] > &': { marginTop: 8, borderTop: '1px solid #9CA3AF', backgroundColor: '#E5E7EB', color: '#374151' },
        },
      },
    },
  },
})

/** Visual comum dos componentes do Tessera. Prop na tela só quando ela for diferente. */
export const createDefaults = ({ main, dark, soft, light, surface, night }: Brand): ComponentDefaults => ({
  button: { borderRadius: 8, fontWeight: 600 },
  textField: { fullWidth: true, passwordToggle: true },
  select: { fullWidth: true },
  numberField: { fullWidth: true },
  datePicker: { fullWidth: true },
  colorPicker: { fullWidth: true, showRgb: true, swatchColumns: 9 },
  card: { variant: 'outlined', borderRadius: 12, borderColor: surface.line },
  tabs: {
    variant: 'scrollable',
    indicator: false,
    gap: 4,
    height: 40,
    padding: '0 16px',
    borderRadius: 10,
    fontWeight: 600,
    textColor: surface.muted,
    hover: { backgroundColor: surface.page, textColor: surface.text },
    selected: { backgroundColor: main, textColor: '#FFFFFF' },
  },
  chip: { uppercase: false, size: 'small' },
  chart: { barRadius: 2 },
  // Anéis escuros alternados e a linha clara por cima, como nos jogos de futebol.
  radarChart: { bandColors: [night.base, night.band], gridColor: 'rgba(255, 255, 255, .16)', colors: [night.line], fillOpacity: 0.35, showMarks: true, fontWeight: 700 },
  // Faixas das notas de 1 a 5.
  attributeList: { ranges: [{ from: 0, color: '#DC2626' }, { from: 3, color: '#A16207' }, { from: 4, color: '#15803D' }], trackColor: surface.page, barThickness: 8, labelColor: 'text.primary' },
  table: { size: 'small', dividers: 'rows', dividerColor: surface.line },
  historyTable: {
    monthUppercase: true,
    header: { backgroundColor: night.base, borderColor: night.band },
    yearStyle: { backgroundColor: dark, fontSize: 16 },
    monthStyle: { backgroundColor: main },
    dayStyle: { backgroundColor: night.day },
    totalStyle: { backgroundColor: light, textColor: dark },
    maxHeight: 'max(420px, calc(100vh - 140px))',
    table: { dividerColor: surface.line },
  },
  list: {
    itemRadius: 8,
    hover: { backgroundColor: soft },
    selected: { backgroundColor: main, textColor: '#FFFFFF' },
  },
  avatar: { backgroundColor: soft, textColor: dark, fontWeight: 700 },
  alert: { borderRadius: 12 },
  emptyState: { iconBackground: soft, iconColor: main, padding: '16px' },
  dateBadge: { backgroundColor: soft, textColor: dark, borderRadius: 10 },
})
