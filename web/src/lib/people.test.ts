import { expect, it } from 'vitest'
import { person } from '../test/fixtures'
import { peopleOptions } from './people'

it('separa mensalistas e suplentes, cada grupo em ordem alfabética', () => {
  const people = [person('1', 'Zeca'), person('2', 'Davi'), person('3', 'Bia'), person('4', 'Caio'), person('5', 'Ângela')]
  expect(peopleOptions(people, ['1', '4']).map(({ label, group }) => `${group}: ${label}`)).toEqual([
    'Mensalistas: Caio', 'Mensalistas: Zeca', 'Suplentes: Ângela', 'Suplentes: Bia', 'Suplentes: Davi',
  ])
})
