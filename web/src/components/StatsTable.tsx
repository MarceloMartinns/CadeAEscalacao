import { Typography } from '@tessera-ts/assets'
import { DataTable } from '@tessera-ts/templates'
import type { ReactNode } from 'react'
import { statInfo, type StatKey } from '../lib/stats'

export interface StatsLine extends Record<StatKey, number> {
  id: string
  name: string
  team?: string
  games?: number
}

const nameAndTeam = ({ name, team }: StatsLine) => (
  <>
    <div>{name}</div>
    {team && <Typography fontSize={13} textColor="text.secondary">{team}</Typography>}
  </>
)

/** Gols, assistências e cartões somados. Clicar no título de uma coluna ordena por ela. */
export function StatsTable({ lines, renderName, highlighted }: { lines: StatsLine[]; renderName?: (line: StatsLine) => ReactNode; highlighted?: string }) {
  const number = (id: StatKey | 'games', header: string, width: number) => ({ id, header, align: 'right' as const, width, searchable: false, field: id, value: (line: StatsLine) => line[id] ?? 0 })
  return (
    <DataTable
      rows={lines}
      getRowId={(line) => line.id}
      aria-label="Gols, assistências e cartões"
      search={lines.length > 8 ? { label: 'Buscar jogador' } : false}
      icon={false}
      pagination={false}
      table={{ rowStyle: (line) => (line.id === highlighted ? { backgroundColor: 'rgba(22, 101, 52, .1)' } : undefined) }}
      emptyState={{ message: 'Ninguém tem gol, assistência ou cartão por enquanto. Eles são informados junto com o placar.', icon: 'file' }}
      columns={[
        { id: 'nome', header: 'Jogador', rowHeader: true, minWidth: 140, value: (line) => [line.name, line.team].filter(Boolean).join(' '), render: renderName ?? nameAndTeam },
        ...statInfo.map(({ key, title }) => ({ ...number(key, title, key === 'goals' ? 84 : 126), ...(key === 'goals' ? { cellStyle: { fontWeight: 700 } } : {}) })),
        // Por último: no celular, os gols aparecem sem rolar a tabela.
        ...(lines.some((l) => l.games !== undefined) ? [number('games', 'Jogos', 84)] : []),
      ]}
    />
  )
}
