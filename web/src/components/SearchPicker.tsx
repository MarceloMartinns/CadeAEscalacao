import Box from '@mui/material/Box'
import { Avatar, IconButton, Skeleton, TextField, Typography } from '@tessera-ts/assets'
import { TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { useGet } from '../api/client'
import type { ClubSummary, Person } from '../api/types'
import { useBrand } from '../theme/brand'

export interface Picked { id: string; name: string; detail: string | null; imageUrl: string | null }

const sources = {
  people: {
    url: '/api/tournaments/people', hint: 'Digite pelo menos 2 letras do apelido ou do nome, ou o e-mail completo.', empty: 'Ninguém com conta encontrado',
    toPicked: (list: unknown) => (list as Person[]).map((p): Picked => ({ id: p.id, name: p.name, detail: p.fullName, imageUrl: p.photoUrl })),
  },
  clubs: {
    url: '/api/clubs/search', hint: 'Digite pelo menos 2 letras do nome do clube.', empty: 'Nenhum clube público encontrado',
    toPicked: (list: unknown) => (list as ClubSummary[]).map((c): Picked => ({ id: c.id, name: c.profile.name, detail: c.profile.region, imageUrl: c.crestUrl })),
  },
}

interface Props {
  source: keyof typeof sources
  label: string
  /** Verbo do botão de cada resultado (ex.: "Convidar"). */
  action: string
  /** Quem já foi escolhido não aparece. */
  excluded: string[]
  disabled?: boolean
  onPick: (picked: Picked) => void
}

/** Busca de pessoas com conta ou de clubes, com um botão "+" em cada resultado. */
export function SearchPicker({ source, label, action, excluded, disabled, onPick }: Props) {
  const { surface } = useBrand()
  const [search, setSearch] = useState('')
  const { url, hint, empty, toPicked } = sources[source]
  const text = search.trim()
  const { data } = useGet<unknown>(text.length >= 2 ? `${url}?text=${encodeURIComponent(text)}` : null)
  const found = data === undefined ? undefined : toPicked(data).filter((p) => !excluded.includes(p.id))

  return (
    <>
      {/* Não é o `SearchField`: ele é um formulário, e este campo também aparece dentro de outro. */}
      <TextField
        label={label} type="search" value={search} onChange={setSearch} helperText={hint}
        // A busca já acontece ao digitar; Enter não envia o painel em volta.
        onKeyDown={(event) => { if (event.key === 'Enter') event.preventDefault() }}
      />
      {text.length >= 2 && (!found ? <Skeleton variant="rounded" height={56} /> : found.length === 0 ? (
        <Typography textColor="text.secondary">{empty} com “{text}”.</Typography>
      ) : (
        <Box component="ul" aria-label="Resultados da busca" sx={{ listStyle: 'none', m: 0, p: 0, display: 'grid', gap: 1 }}>
          {found.map((item) => (
            <Box component="li" key={item.id} sx={{ display: 'flex', alignItems: 'center', gap: 1.5, p: 1.25, borderRadius: 3, border: '1px solid', borderColor: surface.line, bgcolor: surface.soft }}>
              <Avatar name={item.name} src={item.imageUrl ?? undefined} size={36} fontSize={14} decorative />
              <Box sx={{ flex: 1, minWidth: 0 }}>
                <Typography fontWeight={700}>{item.name}</Typography>
                {item.detail && <Typography fontSize={14} textColor="text.secondary">{item.detail}</Typography>}
              </Box>
              <IconButton variant="filled" icon={<TemplateIcon name="add" size="inherit" />} label={`${action} ${item.name}`} showLabelAsTitle disabled={disabled} onClick={() => onPick(item)} />
            </Box>
          ))}
        </Box>
      ))}
    </>
  )
}
