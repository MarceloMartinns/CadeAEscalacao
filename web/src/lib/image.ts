import { api } from '../api/client'

/** Maior lado, em pixels: sobra para o maior lugar em que a imagem aparece. */
const MAX_SIDE = 512

/** A imagem nova com a prévia, `null` para tirar a atual ou `undefined` para deixar como está. */
export type ImageChange = { file: Blob; preview: string } | null | undefined

/** O que mostrar enquanto a mudança não foi salva. */
export const shownImage = (change: ImageChange, currentUrl: string | null) => (change === undefined ? currentUrl : change?.preview ?? null)

/** Envia ou apaga a imagem. Sem mudança, não faz nada. */
export async function saveImage(url: string, change: ImageChange) {
  if (change) await api.put(url, change.file)
  else if (change === null) await api.delete(url)
}

const toDataUrl = (blob: Blob) => new Promise<string>((resolve, reject) => {
  const reader = new FileReader()
  reader.onload = () => resolve(reader.result as string)
  reader.onerror = () => reject(reader.error!)
  reader.readAsDataURL(blob)
})

/**
 * Reduz a imagem no próprio navegador: a foto de celular tem vários megabytes. Redesenhar também tira
 * os dados que a câmera grava no arquivo, como o local onde a foto foi feita.
 */
export async function prepareImage(original: File): Promise<NonNullable<ImageChange>> {
  const bitmap = await createImageBitmap(original)
  const scale = Math.min(1, MAX_SIDE / Math.max(bitmap.width, bitmap.height))
  const canvas = document.createElement('canvas')
  canvas.width = Math.max(1, Math.round(bitmap.width * scale))
  canvas.height = Math.max(1, Math.round(bitmap.height * scale))
  canvas.getContext('2d')!.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
  bitmap.close()
  // WebP guarda o fundo transparente. O navegador que não grava WebP devolve PNG, que a API também aceita.
  const file = await new Promise<Blob>((resolve, reject) => {
    canvas.toBlob((blob) => (blob ? resolve(blob) : reject(new Error('Imagem vazia'))), 'image/webp', 0.9)
  })
  return { file, preview: await toDataUrl(file) }
}
