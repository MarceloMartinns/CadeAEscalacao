import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { PersonCard, ItemCards } from './ItemCard'

it('o cartão abre ao clicar, e o botão da direita age sozinho', async () => {
  const [onOpen, onPay] = [vi.fn(), vi.fn()]
  render(
    <ItemCards label="Avulsos">
      <PersonCard person={{ name: 'Ana' }} detail="1 jogo" onOpen={onOpen} end={<button onClick={onPay}>Pagou</button>} />
      <PersonCard person={{ name: 'Bia' }} />
    </ItemCards>,
  )
  const user = userEvent.setup()
  await user.click(screen.getByRole('button', { name: 'Pagou' }))
  expect([onOpen.mock.calls.length, onPay.mock.calls.length]).toEqual([0, 1])
  await user.click(screen.getByRole('button', { name: /Ana/ }))
  expect(onOpen).toHaveBeenCalledOnce()
  // Sem `onOpen`, o cartão não finge ser um botão.
  expect(screen.queryByRole('button', { name: /Bia/ })).not.toBeInTheDocument()
})
