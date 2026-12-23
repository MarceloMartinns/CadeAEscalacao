import { describe, expect, it } from 'vitest'
import { ana, bia, caio, davi, enzo, gameDay, gameEntry } from '../test/fixtures'
import { gameMessage } from './gameMessage'

const settings = { startTime: '10:30:00', location: 'Quadra 2' }
const teams = [gameEntry(ana, { side: 'A' }), gameEntry(caio, { side: 'A' }), gameEntry(bia, { side: 'B' }), gameEntry(davi, { side: 'B' })]

describe('mensagem do jogo', () => {
  it('com a lista aberta, leva quem vai, quantos faltam, a suplência, quem não vai e o link', () => {
    const day = gameDay({ waiting: [gameEntry(enzo)], out: [{ ...gameEntry(davi) }], playing: [gameEntry(ana), { ...gameEntry(bia), person: null }] })
    expect(gameMessage({ day, settings, link: 'https://example.com/jogos/g1' })).toBe(`*Domingo*
📅 Domingo, 20 de dezembro, às 10:30
📍 Quadra 2

*Vão jogar (2 de 6)*
1. Ana
2. Goleiro de aluguel

⚠️ Faltam 4 jogadores.

*Suplência*
1. Enzo

*Não vão:* Davi

Coloque ou tire seu nome: https://example.com/jogos/g1`)
  })

  it('sem horário, local, suplência ou link, não deixa linhas vazias', () => {
    const text = gameMessage({ day: gameDay({ capacity: 5 }), settings: { startTime: null, location: null } })
    expect(text).toBe('*Domingo*\n📅 Domingo, 20 de dezembro\n\n*Vão jogar (4 de 5)*\n1. Ana\n2. Bia\n3. Caio\n4. Davi\n\n⚠️ Falta 1 jogador.')
  })

  it('com a lista fechada, diz quem está montando os times e não chama mais ninguém', () => {
    const text = gameMessage({ day: gameDay({ status: 'Drafting' }), settings })
    expect(text).toContain('Lista fechada. Ana está montando os times.')
    expect(text).not.toContain('Faltam')
  })

  it('enquanto a dupla escolhe, mostra os times sem o professor e a dupla', () => {
    const playing = [gameEntry(ana), gameEntry(bia), gameEntry(caio, { side: 'A' }), gameEntry(davi, { side: 'B' })]
    expect(gameMessage({ day: gameDay({ status: 'WaitingPartnerChoice', playing }), settings }))
      .toContain('Bia escolhe um time, e Ana vai para o outro.\n\n*Time A*\n1. Caio\n\n*Time B*\n1. Davi')
  })

  it('com a escalação pronta, leva os times com o nome do campeonato', () => {
    const text = gameMessage({ day: gameDay({ status: 'LineupReady', playing: teams, teamA: { name: 'Verde', color: null } }), settings })
    expect(text).toContain('*Verde*\n1. Ana\n2. Caio\n\n*Time B*\n1. Bia\n2. Davi')
    expect(text).toContain('às 10:30')
  })

  it('encerrado, leva o placar; jogo antigo só com o saldo diz quem ganhou', () => {
    const finished = { status: 'Finished', playing: teams } as const
    const text = gameMessage({ day: gameDay({ ...finished, scoreA: 5, scoreB: 3, difference: 2 }), settings })
    expect(text).toContain('🏁 *Time A 5 x 3 Time B*')
    expect(text).not.toContain('Quadra 2')
    expect(gameMessage({ day: gameDay({ ...finished, difference: -2 }), settings })).toContain('🏁 *Time B por 2*')
  })

  it('cancelado, só avisa', () => {
    expect(gameMessage({ day: gameDay({ status: 'Cancelled' }), settings })).toBe('*Domingo*\n📅 Domingo, 20 de dezembro\n\n❌ *Jogo cancelado.*')
  })
})
