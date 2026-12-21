import { Button, FileUpload } from '@tessera-ts/assets'
import { useState } from 'react'
import { prepareImage, type ImageChange } from '../lib/image'
import { useNotify } from './notify'

const MAX_BYTES = 20 * 1024 * 1024

interface ImageFieldProps {
  label: string
  hint: string
  removeLabel: string
  /** Já existe uma imagem salva. */
  hasCurrent: boolean
  value: ImageChange
  onChange: (change: ImageChange) => void
}

/** Escolhe, troca ou tira uma imagem. Nada é enviado aqui: quem usa salva junto com o formulário. */
export function ImageField({ label, hint, removeLabel, hasCurrent, value, onChange }: ImageFieldProps) {
  const notify = useNotify()
  const [original, setOriginal] = useState<File>()

  async function choose(file?: File) {
    try {
      const change = file && await prepareImage(file)
      setOriginal(file)
      onChange(change)
    } catch {
      notify('error', 'Não deu para abrir esta imagem. Escolha outra em PNG, JPG ou WebP.')
    }
  }

  return (
    <>
      <FileUpload
        label={label} accept=".png,.jpg,.jpeg,.webp" maxSize={MAX_BYTES} hint={hint} minHeight={120}
        value={value && original ? [original] : []} onChange={([file]) => void choose(file)}
      />
      {hasCurrent && value === undefined && <Button variant="text" size="small" onClick={() => onChange(null)}>{removeLabel}</Button>}
    </>
  )
}
