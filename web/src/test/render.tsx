import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent, { type UserEvent } from '@testing-library/user-event'
import { expect } from 'vitest'
import type { ClubRole } from '../api/types'
import { createQueryClient } from '../api/queryClient'
import { Root } from '../Root'
import { clubDetails, clubSummary, me, notificationSettings } from './fixtures'
import { serve } from './server'

/** Pessoa logada com um clube. Chame antes de `openSite`; o que o teste servir depois vale por cima. */
export function signIn(role: ClubRole = 'President') {
  serve({
    'GET /api/me': me,
    'GET /api/clubs': [clubSummary(role)],
    'GET /api/clubs/c1': clubDetails(role),
    'GET /api/clubs/c1/championships': [],
    'GET /api/clubs/c1/votes': [],
    'GET /api/clubs/c1/profiles': { seasonName: null, usesFeet: true, hiddenGames: 0, players: [] },
    'GET /api/clubs/c1/tournaments': [],
    'GET /api/home': { games: [], friendlies: [], championships: [], alerts: [] },
    'GET /api/notifications': notificationSettings(),
  })
}

/** Abre o site inteiro num endereço, como no navegador. */
export function openSite(path: string, options?: Parameters<typeof userEvent.setup>[0]) {
  history.replaceState(null, '', path)
  render(<Root client={createQueryClient()} />)
  return userEvent.setup(options)
}

/** Escolhe opções de um `Select` pelo rótulo, na ordem dada. */
export async function choose(user: UserEvent, label: string | RegExp, ...options: string[]) {
  await user.click(screen.getByRole('combobox', { name: label }))
  for (const option of options) await user.click(await screen.findByRole('option', { name: option }))
  if (screen.queryByRole('listbox')) await user.keyboard('{Escape}')
}

/** Abre um `ColorPicker` pelo rótulo e escolhe uma cor pronta pelo nome ou digita o código (#RRGGBB). */
export async function chooseColor(user: UserEvent, label: string, color: string) {
  await user.click(screen.getByRole('combobox', { name: new RegExp(`^${label}`) }))
  const picker = within(await screen.findByRole('dialog', { name: label }))
  if (color.startsWith('#')) {
    const code = picker.getByRole('textbox', { name: 'Código da cor' })
    await user.clear(code)
    await user.type(code, color)
  } else await user.click(picker.getByRole('option', { name: color }))
  await user.click(picker.getByRole('button', { name: 'Concluir' }))
  await waitFor(() => expect(screen.queryByRole('dialog', { name: label })).not.toBeInTheDocument())
}

/** Textos das opções de um `Select`. */
export async function optionsOf(user: UserEvent, label: string | RegExp) {
  await user.click(screen.getByRole('combobox', { name: label }))
  const names = within(await screen.findByRole('listbox')).getAllByRole('option').map((option) => option.textContent)
  await user.keyboard('{Escape}')
  return names
}

export const button = (name: string | RegExp) => screen.getByRole('button', { name })

/** Escolhe uma imagem no campo de arquivo da tela. */
export const chooseFile = (user: UserEvent, name = 'foto.jpg') =>
  user.upload(document.querySelector<HTMLInputElement>('input[type=file]')!, new File(['imagem'], name, { type: 'image/jpeg' }))
