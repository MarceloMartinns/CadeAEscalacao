import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { button } from '../test/render'
import { FormDrawer, SideDrawer } from './SideDrawer'

function openForm(props: Partial<Parameters<typeof FormDrawer>[0]> = {}) {
  const onClose = vi.fn()
  const onSubmit = vi.fn()
  render(<FormDrawer title="Editar datas" submitLabel="Salvar" pending={false} onClose={onClose} onSubmit={onSubmit} {...props}><input aria-label="Nome" /></FormDrawer>)
  return { user: userEvent.setup(), onClose, onSubmit }
}

describe('painel lateral', () => {
  it('é uma janela com o título como nome, e fecha no X e no Esc', async () => {
    const onClose = vi.fn()
    render(<SideDrawer title="Ficha do jogador" onClose={onClose}>Conteúdo</SideDrawer>)
    expect(screen.getByRole('dialog', { name: 'Ficha do jogador' })).toHaveTextContent('Conteúdo')
    await userEvent.click(button('Fechar'))
    await userEvent.keyboard('{Escape}')
    expect(onClose).toHaveBeenCalledTimes(2)
  })

  it('envia pelo botão e pelo Enter', async () => {
    const { user, onSubmit, onClose } = openForm()
    await user.click(button('Salvar'))
    await user.type(screen.getByRole('textbox', { name: 'Nome' }), 'Ana{Enter}')
    expect(onSubmit).toHaveBeenCalledTimes(2)
    expect(onClose).not.toHaveBeenCalled()
  })

  it('"Voltar" fecha sem enviar', async () => {
    const { user, onSubmit, onClose } = openForm()
    await user.click(button('Voltar'))
    expect(onClose).toHaveBeenCalledOnce()
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('não deixa enviar incompleto, nem pelo Enter', async () => {
    const { user, onSubmit } = openForm({ disabled: true })
    expect(button('Salvar')).toBeDisabled()
    await user.type(screen.getByRole('textbox', { name: 'Nome' }), '{Enter}')
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('enquanto salva, o botão avisa e fica parado', () => {
    openForm({ pending: true })
    expect(button('Aguarde…')).toBeDisabled()
  })
})
