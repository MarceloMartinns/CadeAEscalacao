import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { Me } from '../../api/types'
import { championship, me } from '../../test/fixtures'
import { button, choose, chooseColor, openSite, signIn } from '../../test/render'
import { serve, writes } from '../../test/server'
import { ChampionshipForm } from './ChampionshipForm'

/** Digita uma data num campo dividido em dia, mês e ano. */
async function typeDate(user: ReturnType<typeof userEvent.setup>, label: RegExp, digits: string) {
  const field = screen.getByRole('group', { name: label })
  await user.click(field.querySelector('[role=spinbutton]')!)
  await user.keyboard(digits)
}

describe('campeonato', () => {
  const props = { title: 'Criar campeonato', submitLabel: 'Criar', pending: false, onClose: vi.fn() }

  it('pede nome e período, e a temporada leva os anos no nome', async () => {
    const onCreate = vi.fn()
    const user = userEvent.setup()
    render(<ChampionshipForm {...props} modalities={['Futsal', 'Volleyball']} onCreate={onCreate} />)
    await user.type(screen.getByRole('textbox', { name: /Nome do campeonato/ }), 'Domingueira')
    expect(button('Criar')).toBeDisabled()
    await typeDate(user, /Data de início/, '01082026')
    await typeDate(user, /Data de fim/, '30062027')
    await choose(user, /Modalidade/, 'Vôlei')
    await user.click(button('Criar'))

    expect(onCreate).toHaveBeenCalledWith({
      settings: expect.objectContaining({ name: 'Domingueira', modality: 'Volleyball', playersPerSide: 6 }),
      season: { name: 'Temporada 2026/2027', startsOn: '2026-08-01', endsOn: '2027-06-30', ranking: { criteria: ['Points', 'Games', 'Difference'], minimumGames: 5 } },
    })
  })

  it('não aceita o fim antes do início', async () => {
    const user = userEvent.setup()
    render(<ChampionshipForm {...props} modalities={['Futsal']} onCreate={vi.fn()} />)
    await user.type(screen.getByRole('textbox', { name: /Nome do campeonato/ }), 'Domingueira')
    await typeDate(user, /Data de início/, '01082026')
    await typeDate(user, /Data de fim/, '31072026')
    expect(await screen.findByText('O fim não pode ser antes do início.')).toBeInTheDocument()
    expect(button('Criar')).toBeDisabled()
  })

  it('nome e cor dos times são opcionais, mas não podem se repetir', async () => {
    const onSave = vi.fn()
    const user = userEvent.setup()
    render(<ChampionshipForm {...props} initial={championship().settings} onSave={onSave} />)
    expect(button('Criar')).toBeEnabled()
    const nameA = screen.getByRole('textbox', { name: 'Nome do Time A' })
    await user.type(nameA, 'time b')
    expect(screen.getByText('Os times precisam ter nomes diferentes.')).toBeInTheDocument()
    expect(button('Criar')).toBeDisabled()
    await user.clear(nameA)
    await user.type(nameA, 'Preto')
    // Este verde é a cor padrão do time A.
    await chooseColor(user, 'Cor do Time B', '#166534')
    expect(screen.getByText('Os times precisam ter cores diferentes.')).toBeInTheDocument()
    expect(button('Criar')).toBeDisabled()
    await chooseColor(user, 'Cor do Time A', 'Preto')
    await user.click(button('Criar'))
    expect(onSave).toHaveBeenCalledWith(expect.objectContaining({ teamA: { name: 'Preto', color: '#111111' }, teamB: { name: null, color: '#166534' } }))
  })

  it('depois de criado, a modalidade não muda', () => {
    render(<ChampionshipForm {...props} initial={championship().settings} onSave={vi.fn()} />)
    expect(screen.getByRole('combobox', { name: /Modalidade/ })).toHaveAttribute('aria-disabled', 'true')
  })
})

describe('cadastro', () => {
  it('sem cadastro completo, pede os dados antes de qualquer tela', async () => {
    serve({ 'GET /api/me': { ...me, profile: null } satisfies Me })
    openSite('/clubes')
    expect(await screen.findByRole('heading', { name: 'Complete seu cadastro' })).toBeInTheDocument()
    expect(button('Salvar cadastro')).toBeDisabled()
  })

  it('o apelido é opcional, e o ambidestro vale para o pé e a mão', async () => {
    signIn()
    serve({ 'PUT /api/me': undefined })
    const user = openSite('/perfil')
    await user.clear(await screen.findByRole('textbox', { name: /Apelido/ }))
    for (const option of screen.getAllByRole('radio', { name: 'Ambidestro' })) await user.click(option)
    await user.click(button('Salvar cadastro'))

    await screen.findByText('Cadastro salvo.')
    expect(writes()).toEqual([{ method: 'PUT', url: '/api/me', body: { ...me.profile, nickname: null, preferredFoot: 'Both', preferredHand: 'Both' } }])
  })

  it('cada esporte escolhido tem uma aba com as posições dele', async () => {
    signIn()
    serve({ 'GET /api/me': { ...me, profile: { ...me.profile!, positions: [{ modality: 'Futsal', position: 'Pivo' }] } }, 'PUT /api/me': undefined })
    const user = openSite('/perfil')
    await screen.findByRole('button', { name: 'Salvar cadastro' })
    await choose(user, /Modalidades/, 'Futebol 11', 'Vôlei')
    const tabs = screen.getByRole('tablist', { name: 'Posições por esporte' })
    expect(within(tabs).getAllByRole('tab').map((tab) => tab.textContent)).toEqual(['Futsal', 'Futebol 11', 'Vôlei'])
    expect(screen.getByRole('checkbox', { name: 'PIV, Pivô' })).toBeChecked()

    await user.click(within(tabs).getByRole('tab', { name: 'Futebol 11' }))
    await user.click(within(screen.getByRole('group', { name: 'Defesa' })).getByText('ZAG'))
    await user.click(within(tabs).getByRole('tab', { name: 'Vôlei' }))
    await user.click(screen.getByRole('checkbox', { name: 'LIB, Líbero' }))
    // Tirar o esporte tira também as posições dele.
    await choose(user, /Modalidades/, 'Vôlei')
    await user.click(button('Salvar cadastro'))

    await screen.findByText('Cadastro salvo.')
    expect(writes()[0].body).toMatchObject({
      modalities: ['Futsal', 'Football11'], positions: [{ modality: 'Futsal', position: 'Pivo' }, { modality: 'Football11', position: 'CenterBack' }],
    })
  })

  it('o nome é obrigatório', async () => {
    signIn()
    const user = openSite('/perfil')
    await user.clear(await screen.findByRole('textbox', { name: /^Nome/ }))
    expect(button('Salvar cadastro')).toBeDisabled()
  })
})
