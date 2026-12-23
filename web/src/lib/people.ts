import type { Person } from '../api/types'

/** Opções de um `Select` de pessoas: primeiro os mensalistas, depois os suplentes, cada grupo em ordem alfabética. */
export function peopleOptions(people: Iterable<Person>, regularIds: string[]) {
  const regulars = new Set(regularIds)
  return [...people]
    .sort((a, b) => Number(regulars.has(b.id)) - Number(regulars.has(a.id)) || a.name.localeCompare(b.name, 'pt-BR'))
    .map((p) => ({ value: p.id, label: p.name, group: regulars.has(p.id) ? 'Mensalistas' : 'Suplentes' }))
}
