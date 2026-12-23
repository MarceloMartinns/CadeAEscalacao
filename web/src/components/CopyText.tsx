import Stack from '@mui/material/Stack'
import { Button, Typography } from '@tessera-ts/assets'
import { useCopy } from './notify'

/** Texto curto com botão de copiar, como uma chave Pix. `name` diz o que é nos avisos e para os leitores de tela. */
export function CopyText({ name, value, fontSize }: { name: string; value: string; fontSize?: number }) {
  const copy = useCopy()
  return (
    // O botão é mais alto que o texto: a margem negativa não deixa ele esticar a linha.
    <Stack component="span" direction="row" sx={{ display: 'inline-flex', columnGap: 1, flexWrap: 'wrap', alignItems: 'center', overflowWrap: 'anywhere', verticalAlign: 'bottom', '& button': { my: -1 } }}>
      <Typography component="span" fontSize={fontSize} fontWeight={600}>{value}</Typography>
      <Button size="small" variant="text" aria-label={`Copiar ${name}`} onClick={() => void copy(name, value)}>Copiar</Button>
    </Stack>
  )
}
