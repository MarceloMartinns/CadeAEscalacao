import { getContrastRatio } from '@mui/material/styles'
import { describe, expect, it } from 'vitest'
import { colorSwatches } from '../lib/colors'
import { clubBrand, siteBrand, type Brand } from './brand'

const colors = colorSwatches.map(({ color }) => color)
const combinations = colors.flatMap((first) => [[first], ...colors.filter((second) => second !== first).map((second) => [first, second])])

/** Cores livres do seletor: 11 passos de vermelho, verde e azul, do preto ao branco. */
const steps = Array.from({ length: 11 }, (_, step) => Math.round(step * 25.5).toString(16).padStart(2, '0').toUpperCase())
const freeColors = steps.flatMap((red) => steps.flatMap((green) => steps.map((blue) => `#${red}${green}${blue}`)))

/** Textos sobre fundos que aparecem nas telas. */
const pairs = ({ main, dark, soft, light, surface, night, hero }: Brand) => ({
  'botão': ['#FFFFFF', main],
  'cor principal na página': [main, surface.page],
  'cor principal no fundo claro': [main, soft],
  'cor principal ao passar o mouse': [main, light],
  'avatar': [dark, soft],
  'texto na página': [surface.text, surface.page],
  'texto secundário na página': [surface.muted, surface.page],
  'topo': [hero.text, hero.background],
  'subtítulo do topo': [hero.subtitle, hero.background],
  'gráfico de atributos': [night.line, night.base],
})

/** Combinações sem o contraste AA de texto normal (4,5). */
const unreadable = (name: string, brand: Brand) => Object.entries(pairs(brand))
  .filter(([, [text, background]]) => getContrastRatio(text, background) < 4.5)
  .map(([pair]) => `${name}: ${pair}`)

describe('cores da identidade', () => {
  it('as cores do site têm contraste AA', () => {
    expect(unreadable('site', siteBrand)).toEqual([])
  })

  it('qualquer clube com as cores da lista tem contraste AA', () => {
    expect(combinations.length).toBe(colors.length ** 2)
    expect(combinations.flatMap((club) => unreadable(club.join('+'), clubBrand(club)))).toEqual([])
  })

  it('qualquer cor livre, sozinha ou com outra, tem contraste AA', () => {
    const clubs = freeColors.flatMap((color, index) => [[color], [color, freeColors[(index * 7 + 5) % freeColors.length]]])
    expect(clubs.flatMap((club) => unreadable(club.join('+'), clubBrand(club)))).toEqual([])
  })

  it('o topo usa a cor principal como ela é, e as outras viram a faixa', () => {
    expect(clubBrand(['#FACC15', '#111111', '#B91C1C']).hero).toMatchObject({ background: '#FACC15', text: '#000000', stripes: ['#111111', '#B91C1C'] })
  })

  it('um clube amarelo e preto usa botões pretos', () => {
    expect(clubBrand(['#FACC15', '#111111']).main).toBe('#111111')
  })

  it('sem outra cor legível, escurece a principal', () => {
    expect(clubBrand(['#FACC15']).main).not.toBe('#FACC15')
  })
})
