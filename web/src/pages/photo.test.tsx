import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Me } from '../api/types'
import { ana, bia, championship, clubDetails, gameDay, gameEntry, me, member } from '../test/fixtures'
import { button, chooseFile, openSite, signIn } from '../test/render'
import { Problem, sentImage, serve, writes } from '../test/server'

/** Fotos na tela, que são decorativas: o nome fica ao lado. */
const photos = () => [...document.querySelectorAll('img')].map((image) => image.getAttribute('src')).filter((src) => src !== '/favicon.svg')
const sent = () => writes().map(({ method, url }) => `${method} ${url}`)

describe('foto do usuário', () => {
  it('mostra a prévia, envia reduzida depois dos dados e passa a valer no menu', async () => {
    signIn()
    let current: Me = me
    serve({ 'GET /api/me': () => current, 'PUT /api/me': undefined, 'PUT /api/me/photo': () => { current = { ...me, photoUrl: '/nova.webp' } } })
    const user = openSite('/perfil')
    await screen.findByRole('button', { name: 'Salvar cadastro' })
    expect(screen.queryByRole('button', { name: 'Tirar foto' })).not.toBeInTheDocument()
    await chooseFile(user)
    await waitFor(() => expect(photos()).toEqual([expect.stringMatching(/^data:image\/webp/)]))
    expect(writes()).toEqual([])

    await user.click(button('Salvar cadastro'))
    await screen.findByText('Cadastro salvo.')
    expect(sent()).toEqual(['PUT /api/me', 'PUT /api/me/photo'])
    expect(await sentImage(1)).toBe('image/webp 512x256')
    // No menu e no formulário.
    await waitFor(() => expect(photos()).toEqual(['/nova.webp', '/nova.webp']))
  })

  it('salvar os dados não mexe na foto', async () => {
    signIn()
    serve({ 'GET /api/me': { ...me, photoUrl: '/ana.webp' }, 'PUT /api/me': undefined })
    const user = openSite('/perfil')
    await user.click(await screen.findByRole('button', { name: 'Salvar cadastro' }))
    await screen.findByText('Cadastro salvo.')
    expect(sent()).toEqual(['PUT /api/me'])
  })

  it('tira a foto ao salvar', async () => {
    signIn()
    serve({ 'GET /api/me': { ...me, photoUrl: '/ana.webp' }, 'PUT /api/me': undefined, 'DELETE /api/me/photo': undefined })
    const user = openSite('/perfil')
    await user.click(await screen.findByRole('button', { name: 'Tirar foto' }))
    await user.click(button('Salvar cadastro'))
    await screen.findByText('Cadastro salvo.')
    expect(sent()).toEqual(['PUT /api/me', 'DELETE /api/me/photo'])
  })

  it('se o envio falhar, a foto escolhida continua ali para tentar de novo', async () => {
    signIn()
    serve({ 'PUT /api/me': undefined, 'PUT /api/me/photo': new Problem(422, 'A imagem não foi salva.') })
    const user = openSite('/perfil')
    await screen.findByRole('button', { name: 'Salvar cadastro' })
    await chooseFile(user)
    await waitFor(() => expect(photos()).toHaveLength(1))
    await user.click(button('Salvar cadastro'))
    expect(await screen.findByText('A imagem não foi salva.')).toBeInTheDocument()
    expect(photos()).toEqual([expect.stringMatching(/^data:/)])
  })

  it('aparece na lista do jogo e nos membros do clube', async () => {
    const withPhoto = { ...ana, photoUrl: '/ana.webp' }
    signIn()
    serve({
      'GET /api/game-days/g1': gameDay({ playing: [gameEntry(withPhoto), gameEntry(bia)] }),
      'GET /api/championships/k1': championship(),
      'GET /api/clubs/c1': { ...clubDetails(), members: [member(withPhoto, { role: 'President' })] },
    })
    const user = openSite('/jogos/g1')
    await screen.findByRole('list', { name: /^Vão jogar/ })
    await waitFor(() => expect(photos()).toEqual(['/ana.webp']))
    await user.click(screen.getAllByRole('link', { name: /Aurora/ })[0])
    await user.click(await screen.findByRole('tab', { name: 'Membros' }))
    await waitFor(() => expect(photos()).toEqual(['/ana.webp']))
  })
})
