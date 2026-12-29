import type { Modality, Position, SportPosition } from '../api/types'

export type Line = 'defense' | 'midfield' | 'attack'
interface PositionInfo { position: Position; code: string; name: string; line: Line }

/** Esportes na ordem das abas do cadastro. */
export const modalityOrder: Modality[] = ['Futsal', 'Football7', 'Football11', 'Basketball', 'Volleyball']

export const lineLabel: Record<Line, string> = { defense: 'Defesa', midfield: 'Meio', attack: 'Ataque' }

const info = (line: Line, position: Position, code: string, name: string): PositionInfo => ({ line, position, code, name })

/** Posições de cada esporte, com a sigla, o nome e o setor. A mesma posição pode ter outra sigla em outro esporte. */
export const positionsOf: Record<Modality, PositionInfo[]> = {
  Futsal: [
    info('defense', 'Goalkeeper', 'GOL', 'Goleiro'),
    info('defense', 'Fixo', 'FIX', 'Fixo'),
    info('midfield', 'RightAla', 'ALA D', 'Ala Direito'),
    info('midfield', 'LeftAla', 'ALA E', 'Ala Esquerdo'),
    info('attack', 'Pivo', 'PIV', 'Pivô'),
  ],
  Football7: [
    info('defense', 'Goalkeeper', 'GOL', 'Goleiro'),
    info('defense', 'Fixo', 'FIX', 'Fixo'),
    info('defense', 'CenterBack', 'ZAG', 'Zagueiro'),
    info('defense', 'RightBack', 'LAT D', 'Lateral Direito'),
    info('defense', 'LeftBack', 'LAT E', 'Lateral Esquerdo'),
    info('midfield', 'DefensiveMidfielder', 'VOL', 'Volante'),
    info('midfield', 'Midfielder', 'MEI', 'Meio-campista'),
    info('midfield', 'RightAla', 'ALA D', 'Ala Direito'),
    info('midfield', 'LeftAla', 'ALA E', 'Ala Esquerdo'),
    info('attack', 'Forward', 'ATA', 'Atacante'),
    info('attack', 'Pivo', 'PIV', 'Pivô'),
  ],
  Football11: [
    info('defense', 'Goalkeeper', 'GOL', 'Goleiro'),
    info('defense', 'RightBack', 'LD', 'Lateral Direito'),
    info('defense', 'LeftBack', 'LE', 'Lateral Esquerdo'),
    info('defense', 'CenterBack', 'ZAG', 'Zagueiro'),
    info('midfield', 'DefensiveMidfielder', 'VOL', 'Volante'),
    info('midfield', 'Midfielder', 'MC', 'Meio-campista'),
    info('midfield', 'AttackingMidfielder', 'MEI', 'Meia-atacante'),
    info('midfield', 'RightMidfielder', 'MD', 'Meia Direito'),
    info('midfield', 'LeftMidfielder', 'ME', 'Meia Esquerdo'),
    info('attack', 'RightWinger', 'PD', 'Ponta Direita'),
    info('attack', 'LeftWinger', 'PE', 'Ponta Esquerda'),
    info('attack', 'SecondStriker', 'SA', 'Segundo Atacante'),
    info('attack', 'CenterForward', 'CA', 'Centroavante'),
  ],
  Basketball: [
    info('midfield', 'PointGuard', 'PG', 'Point Guard (Armador)'),
    info('midfield', 'ShootingGuard', 'SG', 'Shooting Guard (Ala-armador)'),
    info('attack', 'SmallForward', 'SF', 'Small Forward (Ala)'),
    info('attack', 'PowerForward', 'PF', 'Power Forward (Ala-pivô)'),
    info('defense', 'Center', 'C', 'Center (Pivô)'),
  ],
  Volleyball: [
    info('midfield', 'Setter', 'LEV', 'Levantador'),
    info('attack', 'Opposite', 'OPO', 'Oposto'),
    info('attack', 'OutsideHitter', 'PON', 'Ponteiro'),
    info('attack', 'MiddleBlocker', 'CEN', 'Central'),
    info('defense', 'Libero', 'LIB', 'Líbero'),
  ],
}

/** As escolhidas de um esporte, na ordem da lista dele. */
export const chosenOf = (positions: SportPosition[], modality: Modality) =>
  positionsOf[modality].filter(({ position }) => positions.some((p) => p.modality === modality && p.position === position))

/** Siglas para as linhas curtas: "GOL/ALA D". */
export const positionCodes = (positions: SportPosition[]) =>
  modalityOrder.flatMap((modality) => chosenOf(positions, modality).map(({ code }) => code)).join('/')

/** Os dois lados de uma posição contam como a mesma: ala direito e ala esquerdo. */
const roleOf = ({ position }: SportPosition) => position.replace(/^(Right|Left)/, '')
export const sharePosition = (a: SportPosition[], b: SportPosition[]) =>
  a.some((x) => b.some((y) => x.modality === y.modality && roleOf(x) === roleOf(y)))
