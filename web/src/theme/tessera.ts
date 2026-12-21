import { createTesseraTheme, type ComponentDefaults } from '@tessera-ts/assets'
import '@tessera-ts/templates'

/** Verde do gramado. Texto branco sobre `main` e `dark` tem contraste AA. */
export const green = { main: '#166534', dark: '#14532D', soft: '#DCFCE7', light: '#F0FDF4', border: '#86EFAC' }

/** Cores dos dois times. Texto branco sobre as duas tem contraste AA. */
export const sideColor = { A: '#166534', B: '#9A3412' } as const

/** Fundo e texto de cada resultado nas tabelas. Todos com contraste AA. */
export const outcomeColor = {
  win: { backgroundColor: green.soft, textColor: green.dark },
  draw: { backgroundColor: '#FEF3C7', textColor: '#713F12' },
  loss: { backgroundColor: '#FDE2E7', textColor: '#7F1D2D' },
}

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

export const surface = { page: '#EDF2EE', soft: '#F6F9F7', line: '#DDE5DF', text: '#14231A', muted: '#4B5F52' }

export const theme = createTesseraTheme({
  palette: {
    primary: { main: green.main, dark: green.dark, light: green.border },
    secondary: { main: '#9A3412' },
    text: { primary: surface.text, secondary: surface.muted },
  },
  typography: { button: { textTransform: 'none' } },
  components: {
    // A margem do MUI (-11px) conta com um respiro que o círculo do Tessera não tem: sem isto, ele passa 2px do título.
    MuiFormControlLabel: { styleOverrides: { root: { '&:has(.MuiRadio-root)': { marginLeft: -9 } } } },
  },
})

/** Visual comum dos componentes do Tessera. Prop na tela só quando ela for diferente. */
export const defaults: ComponentDefaults = {
  button: { borderRadius: 8, fontWeight: 600 },
  textField: { fullWidth: true, passwordToggle: true },
  select: { fullWidth: true },
  numberField: { fullWidth: true },
  datePicker: { fullWidth: true },
  card: { variant: 'outlined', borderRadius: 12, borderColor: surface.line },
  modal: { borderRadius: 12, headerStyle: { padding: '12px 24px 0', minHeight: 0 }, contentStyle: { padding: '4px 24px 20px' } },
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
    selected: { backgroundColor: green.main, textColor: '#FFFFFF' },
  },
  chip: { uppercase: false, size: 'small' },
  chart: { barRadius: 2 },
  // Anéis escuros alternados e a linha clara por cima, como nos jogos de futebol.
  radarChart: { bandColors: ['#14231A', '#2F4638'], gridColor: 'rgba(255, 255, 255, .16)', colors: ['#4ADE80'], fillOpacity: 0.35, showMarks: true, fontWeight: 700 },
  // Faixas das notas de 1 a 5.
  attributeList: { ranges: [{ from: 0, color: '#DC2626' }, { from: 3, color: '#A16207' }, { from: 4, color: '#15803D' }], trackColor: surface.page, barThickness: 8, labelColor: 'text.primary' },
  table: { size: 'small', dividers: 'rows', dividerColor: surface.line },
  historyTable: {
    monthUppercase: true,
    header: { backgroundColor: surface.text, borderColor: '#2F4638' },
    yearStyle: { backgroundColor: green.dark, fontSize: 16 },
    monthStyle: { backgroundColor: green.main },
    dayStyle: { backgroundColor: '#0F2A1B' },
    totalStyle: { backgroundColor: green.light, textColor: green.dark },
    maxHeight: 'max(420px, calc(100vh - 140px))',
    table: { dividerColor: surface.line },
  },
  list: {
    itemRadius: 8,
    hover: { backgroundColor: green.soft },
    selected: { backgroundColor: green.main, textColor: '#FFFFFF' },
  },
  avatar: { backgroundColor: green.soft, textColor: green.dark, fontWeight: 700 },
  alert: { borderRadius: 12 },
  emptyState: { iconBackground: green.soft, iconColor: green.main, padding: '16px' },
  dateBadge: { backgroundColor: green.soft, textColor: green.dark, borderRadius: 10 },
}
