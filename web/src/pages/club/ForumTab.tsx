import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Avatar, Button, Chip, IconButton, Progress, Switch, TextField, Typography } from '@tessera-ts/assets'
import { EmptyState, TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { api, useAction, useGet } from '../../api/client'
import type { ClubDetails, TopicDetails, TopicSummary } from '../../api/types'
import { Async } from '../../components/Async'
import { ItemCard, ItemCards } from '../../components/ItemCard'
import { Row, Rows, Section } from '../../components/Section'
import { FormDrawer, SideDrawer } from '../../components/SideDrawer'
import { formatDateTime } from '../../lib/format'
import type { ClubTabProps } from './ClubPage'

const plural = (count: number, one: string, many: string) => `${count} ${count === 1 ? one : many}`

/** Resenha do clube: qualquer membro abre um assunto ou uma enquete, e todos comentam, curtem e votam. */
export function ForumTab({ club }: ClubTabProps) {
  const topics = useGet<TopicSummary[]>(`/api/clubs/${club.id}/topics`)
  const [creating, setCreating] = useState(false)
  const [openId, setOpenId] = useState<string | null>(null)

  return (
    <>
      <Section title="Resenha" icon="chat" description="O papo do clube. Abra um assunto ou uma enquete; todos os membros comentam, curtem e votam." actions={<Button aria-haspopup="dialog" onClick={() => setCreating(true)}>Novo tópico</Button>}>
        <Async query={topics}>
          {(list) => list.length === 0
            ? <EmptyState icon={<TemplateIcon name="chat" size="inherit" />} message="Nenhum tópico ainda" description="Comece a resenha: um assunto, uma provocação ou uma enquete." />
            : (
              <ItemCards label="Tópicos" min={640}>
                {list.map((topic) => (
                  <ItemCard key={topic.id} person={topic.author} onOpen={() => setOpenId(topic.id)}>
                    <Typography fontWeight={600}>{topic.title}</Typography>
                    <Typography fontSize={14} textColor="text.secondary">
                      {[`${topic.author.name}, ${formatDateTime(topic.createdAt)}`, plural(topic.comments, 'comentário', 'comentários'), plural(topic.likes, 'curtida', 'curtidas')].join(' · ')}
                    </Typography>
                    {topic.isPoll && <Box sx={{ mt: 0.5 }}><Chip label="Enquete" color="info" /></Box>}
                  </ItemCard>
                ))}
              </ItemCards>
            )}
        </Async>
      </Section>
      {creating && <TopicForm club={club} onClose={() => setCreating(false)} onCreated={setOpenId} />}
      {openId && <TopicDrawer topicId={openId} onClose={() => setOpenId(null)} />}
    </>
  )
}

/** Novo tópico, com enquete opcional de 2 a 10 opções. */
function TopicForm({ club, onClose, onCreated }: { club: ClubDetails; onClose: () => void; onCreated: (id: string) => void }) {
  const { run, pending } = useAction()
  const [title, setTitle] = useState('')
  const [body, setBody] = useState('')
  const [isPoll, setIsPoll] = useState(false)
  const [options, setOptions] = useState(['', ''])
  const filled = options.map((o) => o.trim()).filter(Boolean)

  return (
    <FormDrawer
      title="Novo tópico" submitLabel="Publicar" pending={pending} disabled={!title.trim() || (isPoll && filled.length < 2)} onClose={onClose}
      onSubmit={() => {
        let id = ''
        void run(async () => {
          id = (await api.post<{ id: string }>(`/api/clubs/${club.id}/topics`, { title: title.trim(), body: body.trim() || null, options: isPoll ? filled : [] })).id
        }, 'Tópico publicado.').then((ok) => {
          if (!ok) return
          onClose()
          onCreated(id)
        })
      }}
    >
      <TextField label="Título" required value={title} onChange={setTitle} maxLength={120} />
      <TextField label={isPoll ? 'Explicação (opcional)' : 'Texto (opcional)'} multiline minRows={3} value={body} onChange={setBody} maxLength={4000} />
      <Switch label="Fazer uma enquete" checked={isPoll} onChange={setIsPoll} />
      {isPoll && (
        <Stack role="group" aria-label="Opções da enquete" sx={{ gap: 1.5 }}>
          {options.map((option, index) => (
            <Stack key={index} direction="row" sx={{ gap: 1, alignItems: 'center' }}>
              <Box sx={{ flex: 1 }}>
                <TextField label={`Opção ${index + 1}`} value={option} maxLength={80} onChange={(value) => setOptions(options.map((o, i) => (i === index ? value : o)))} />
              </Box>
              {options.length > 2 && (
                <IconButton size="small" iconColor="error.main" icon={<TemplateIcon name="close" size="inherit" />} label={`Tirar a opção ${index + 1}`} onClick={() => setOptions(options.filter((_, i) => i !== index))} />
              )}
            </Stack>
          ))}
          {options.length < 10 && <Box><Button variant="text" startIcon={<TemplateIcon name="add" size="inherit" />} onClick={() => setOptions([...options, ''])}>Adicionar opção</Button></Box>}
        </Stack>
      )}
    </FormDrawer>
  )
}

/** Botão de curtir: o número fica visível e o nome diz o que o clique faz. */
function LikeButton({ count, liked, what, onToggle, disabled }: { count: number; liked: boolean; what: string; onToggle: () => void; disabled: boolean }) {
  return (
    <Button
      size="small" variant={liked ? 'contained' : 'outlined'} disabled={disabled} startIcon={<TemplateIcon name="thumbUp" size="inherit" />}
      aria-label={`${liked ? 'Tirar a curtida' : 'Curtir'} ${what} (${plural(count, 'curtida', 'curtidas')})`} onClick={onToggle}
    >
      {count}
    </Button>
  )
}

/** O tópico aberto: texto, enquete, curtidas e comentários. */
function TopicDrawer({ topicId, onClose }: { topicId: string; onClose: () => void }) {
  const topic = useGet<TopicDetails>(`/api/topics/${topicId}`)
  const { run, pending } = useAction()
  const [comment, setComment] = useState('')
  const [deleting, setDeleting] = useState(false)
  const url = `/api/topics/${topicId}`

  if (deleting && topic.data) {
    return (
      <FormDrawer
        title="Apagar tópico" submitLabel="Apagar" danger pending={pending} onClose={() => setDeleting(false)}
        onSubmit={() => void run(() => api.delete(url), 'Tópico apagado.').then((ok) => ok && onClose())}
      >
        <Typography>O tópico "{topic.data.title}" e todos os comentários dele vão sumir. Não dá para desfazer.</Typography>
      </FormDrawer>
    )
  }

  return (
    <SideDrawer
      title={topic.data?.title ?? 'Tópico'} onClose={onClose}
      onSubmit={() => void run(() => api.post(`${url}/comments`, { text: comment.trim() })).then((ok) => ok && setComment(''))}
      footer={(
        <Stack direction="row" sx={{ gap: 1, alignItems: 'flex-end', width: '100%' }}>
          <Box sx={{ flex: 1 }}><TextField label="Seu comentário" multiline maxRows={4} value={comment} onChange={setComment} maxLength={2000} /></Box>
          <Button type="submit" disabled={pending || !comment.trim()}>Comentar</Button>
        </Stack>
      )}
    >
      <Async query={topic}>
        {(data) => {
          const totalVotes = data.options.reduce((sum, o) => sum + o.votes, 0)
          return (
            <>
              <Stack direction="row" sx={{ gap: 1.25, alignItems: 'center' }}>
                <Avatar name={data.author.name} src={data.author.photoUrl ?? undefined} size={36} fontSize={13} decorative />
                <Box sx={{ flex: 1, minWidth: 0 }}>
                  <Typography fontWeight={600}>{data.author.name}</Typography>
                  <Typography fontSize={13} textColor="text.secondary">{formatDateTime(data.createdAt)}</Typography>
                </Box>
                {data.canDelete && <Button size="small" variant="text" onClick={() => setDeleting(true)}>Apagar tópico</Button>}
              </Stack>
              {data.body && <Box sx={{ whiteSpace: 'pre-wrap' }}><Typography>{data.body}</Typography></Box>}

              {data.options.length > 0 && (
                <Stack component="ul" aria-label="Enquete" sx={{ listStyle: 'none', m: 0, p: 0, gap: 1.5 }}>
                  {data.options.map((option) => {
                    const mine = data.myOptionId === option.id
                    const percent = totalVotes === 0 ? 0 : Math.round((100 * option.votes) / totalVotes)
                    return (
                      <Box component="li" key={option.id}>
                        <Stack direction="row" sx={{ gap: 1, alignItems: 'center', justifyContent: 'space-between' }}>
                          <Typography fontWeight={mine ? 700 : 400}>{option.text}</Typography>
                          {mine
                            ? <Chip label="Seu voto" color="success" />
                            : <Button size="small" variant="outlined" disabled={pending} aria-label={`Votar em ${option.text}`} onClick={() => void run(() => api.put(`${url}/vote`, { optionId: option.id }), 'Voto registrado.')}>Votar</Button>}
                        </Stack>
                        <Progress value={percent} label={`${option.text}: ${plural(option.votes, 'voto', 'votos')}`} showValue formatValue={() => `${percent}%`} />
                      </Box>
                    )
                  })}
                </Stack>
              )}

              <Box>
                <LikeButton count={data.likes} liked={data.likedByMe} what="o tópico" disabled={pending} onToggle={() => void run(() => api.put(`${url}/like`, { liked: !data.likedByMe }))} />
              </Box>

              <Typography component="h3" fontSize={16} fontWeight={700}>{plural(data.comments.length, 'comentário', 'comentários')}</Typography>
              {data.comments.length > 0 && (
                <Rows label="Comentários" min={720}>
                  {data.comments.map((c) => (
                    <Row
                      key={c.id} person={c.author}
                      end={(
                        <>
                          <LikeButton count={c.likes} liked={c.likedByMe} what={`o comentário de ${c.author.name}`} disabled={pending} onToggle={() => void run(() => api.put(`${url}/comments/${c.id}/like`, { liked: !c.likedByMe }))} />
                          {c.canDelete && <IconButton size="small" iconColor="error.main" icon={<TemplateIcon name="delete" size="inherit" />} label={`Apagar o comentário de ${c.author.name}`} disabled={pending} onClick={() => void run(() => api.delete(`${url}/comments/${c.id}`), 'Comentário apagado.')} />}
                        </>
                      )}
                    >
                      <Box sx={{ minWidth: 0, py: 0.5 }}>
                        <Typography fontSize={14} fontWeight={600}>{c.author.name} <Typography component="span" fontSize={13} textColor="text.secondary">{formatDateTime(c.createdAt)}</Typography></Typography>
                        <Box sx={{ whiteSpace: 'pre-wrap' }}><Typography>{c.text}</Typography></Box>
                      </Box>
                    </Row>
                  ))}
                </Rows>
              )}
            </>
          )
        }}
      </Async>
    </SideDrawer>
  )
}
