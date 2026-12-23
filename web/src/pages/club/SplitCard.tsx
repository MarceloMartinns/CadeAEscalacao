import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, Chip, Typography } from '@tessera-ts/assets'
import { TemplateIcon } from '@tessera-ts/templates'
import { api, useAction } from '../../api/client'
import type { ExpenseSplit, Person } from '../../api/types'
import { PersonCard, ItemCards } from '../../components/ItemCard'
import { formatDate, formatMoney } from '../../lib/format'
import { useBrand } from '../../theme/brand'

/** Um rateio com quem falta pagar à vista; a diretoria marca ali mesmo. O membro recebe da API só a própria parte. */
export function SplitCard({ split, canManage, onOpen }: { split: ExpenseSplit; canManage: boolean; onOpen: () => void }) {
  const { surface } = useBrand()
  const { run, pending } = useAction()
  const owing = split.shares.filter((s) => !s.isPaid)
  const paid = split.shares.filter((s) => s.isPaid)
  const missing = owing.reduce((sum, s) => sum + s.amount, 0)
  const markPaid = ({ id, name }: Person) => void run(() => api.put(`/api/splits/${split.id}/people/${id}/paid`, { isPaid: true }), `${name} pagou.`)

  return (
    <Box component="li" sx={{ p: 2, border: `1px solid ${surface.line}`, borderRadius: '12px', bgcolor: surface.soft }}>
      <Stack direction="row" sx={{ gap: 1.5, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between' }}>
        <Box sx={{ minWidth: 0 }}>
          <Typography component="h3" fontSize={16} fontWeight={700}>{split.title}</Typography>
          <Typography fontSize={13} textColor="text.secondary">{formatDate(split.date)} · {formatMoney(split.total)} entre {split.people} {split.people === 1 ? 'pessoa' : 'pessoas'}</Typography>
        </Box>
        {canManage
          ? (
            <Stack direction="row" sx={{ gap: 1.5, alignItems: 'center' }}>
              <Typography fontWeight={700} textColor={missing > 0 ? '#B91C1C' : '#166534'}>{missing > 0 ? `Faltam ${formatMoney(missing)}` : 'Tudo pago'}</Typography>
              <Button size="small" variant="outlined" aria-haspopup="dialog" aria-label={`Editar ${split.title}`} onClick={onOpen}>Editar</Button>
            </Stack>
          )
          : split.shares.map((mine) => (
            <Typography key={mine.person.id} fontWeight={700} textColor={mine.isPaid ? '#166534' : '#B91C1C'}>{mine.isPaid ? 'Você pagou' : 'Você deve'} {formatMoney(mine.amount)}</Typography>
          ))}
      </Stack>
      {canManage && owing.length > 0 && (
        <Box sx={{ mt: 2 }}>
          <Typography component="h4" fontSize={14} fontWeight={700}>Falta pagar ({owing.length})</Typography>
          <Box sx={{ mt: 1.5 }}>
            <ItemCards label={`Falta pagar ${split.title}`} min={260}>
              {owing.map(({ person, amount }) => (
                <PersonCard
                  key={person.id} person={person} detail={formatMoney(amount)}
                  end={<Button size="small" variant="outlined" disabled={pending} aria-label={`Marcar que ${person.name} pagou ${split.title}`} onClick={() => markPaid(person)}>Pagou</Button>}
                />
              ))}
            </ItemCards>
          </Box>
        </Box>
      )}
      {canManage && paid.length > 0 && (
        <Box sx={{ mt: 2 }}>
          <Typography component="h4" fontSize={14} fontWeight={700}>Já pagaram ({paid.length})</Typography>
          <Stack component="ul" aria-label={`Já pagaram ${split.title}`} direction="row" sx={{ listStyle: 'none', m: 0, mt: 1, p: 0, gap: 1, flexWrap: 'wrap' }}>
            {paid.map(({ person }) => <li key={person.id}><Chip size="medium" icon={<TemplateIcon name="check" size="inherit" />} label={person.name} /></li>)}
          </Stack>
        </Box>
      )}
    </Box>
  )
}
