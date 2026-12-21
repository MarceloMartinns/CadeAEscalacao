/** Tira acentos e maiúsculas, para "jose" achar "José". */
const fold = (text: string) => text.normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase('pt-BR').trim()

/** A busca aparece em algum dos textos, sem ligar para acentos e maiúsculas. Busca vazia acha tudo. */
export function matchesSearch(search: string, ...texts: (string | null | undefined)[]) {
  const wanted = fold(search)
  return texts.some((text) => text != null && fold(text).includes(wanted))
}
