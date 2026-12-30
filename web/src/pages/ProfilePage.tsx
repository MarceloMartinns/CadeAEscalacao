import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Avatar, Button, Card, DatePicker, NumberField, RadioGroup, Select, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction, useGet } from '../api/client'
import type { Laterality, Me, Modality } from '../api/types'
import { Async } from '../components/Async'
import { ImageField } from '../components/ImageField'
import { Page } from '../components/Page'
import { PositionPicker } from '../components/Positions'
import { PushSettings } from '../components/PushSettings'
import { parseDate, toIsoDate } from '../lib/format'
import { saveImage, shownImage, type ImageChange } from '../lib/image'
import { lateralityLabel, modalityLabel, optionsOf } from '../lib/labels'
import { MyData } from './privacy/MyData'

export function ProfilePage() {
  const me = useGet<Me>('/api/me')
  return (
    <Page title="Meu cadastro" icon="person" subtitle="Estes dados e a foto aparecem na sua ficha para quem é do mesmo clube. E-mail e data de nascimento ficam só com você.">
      <Box sx={{ mb: 2.5 }}><Card padding={24} borderRadius={16}><Async query={me}>{(data) => <ProfileForm me={data} />}</Async></Card></Box>
      <PushSettings />
      <MyData />
    </Page>
  )
}

export function ProfileForm({ me }: { me: Me }) {
  const { run, pending } = useAction()
  const isNew = me.profile === null
  const [form, setForm] = useState({
    firstName: me.profile?.firstName ?? '',
    lastName: me.profile?.lastName ?? '',
    nickname: me.profile?.nickname ?? '',
    weightKg: me.profile?.weightKg ?? null,
    heightCm: me.profile?.heightCm ?? null,
    birthDate: me.profile ? parseDate(me.profile.birthDate) : null,
    preferredFoot: me.profile?.preferredFoot ?? null,
    preferredHand: me.profile?.preferredHand ?? null,
    modalities: me.profile?.modalities ?? [],
    positions: me.profile?.positions ?? [],
  })
  const [photo, setPhoto] = useState<ImageChange>()
  const set = (change: Partial<typeof form>) => setForm((current) => ({ ...current, ...change }))
  const birthDate = form.birthDate && !Number.isNaN(form.birthDate.getTime()) ? form.birthDate : null
  const isComplete = form.firstName && form.lastName && form.weightKg && form.heightCm && birthDate && form.preferredFoot && form.preferredHand && form.modalities.length > 0

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault()
        if (!birthDate) return
        void run(async () => {
          await api.put('/api/me', { ...form, positions: form.positions.filter((p) => form.modalities.includes(p.modality)), nickname: form.nickname.trim() || null, birthDate: toIsoDate(birthDate) })
          await saveImage('/api/me/photo', photo)
        }, 'Cadastro salvo.').then((ok) => ok && setPhoto(undefined))
      }}
    >
      <Stack spacing={2.5}>
        {isNew && (
          <div>
            <Typography component="h1" fontSize={24} fontWeight={700}>Complete seu cadastro</Typography>
            <Typography fontSize={14} textColor="text.secondary">
              Nome, idade, peso, altura, pé e mão aparecem na sua ficha para quem é do mesmo clube. E-mail e data de nascimento ficam só com você.
            </Typography>
          </div>
        )}
        <Typography fontSize={14} textColor="text.secondary">Conta: {me.email}</Typography>
        <Stack direction={{ xs: 'column', sm: 'row' }} sx={{ gap: 2.5, alignItems: 'center' }}>
          <Avatar name={form.nickname || `${form.firstName} ${form.lastName}`} src={shownImage(photo, me.photoUrl) ?? undefined} size={112} fontSize={36} decorative />
          <Box sx={{ flex: 1, width: '100%', minWidth: 0 }}>
            <ImageField label="Foto" hint="Opcional. PNG, JPG ou WebP. Sem ela, aparecem suas iniciais." removeLabel="Tirar foto" hasCurrent={me.photoUrl !== null} value={photo} onChange={setPhoto} />
          </Box>
        </Stack>
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: 'minmax(0, 1fr)', sm: 'repeat(2, minmax(0, 1fr))', md: 'repeat(3, minmax(0, 1fr))' } }}>
          <TextField label="Nome" autoComplete="given-name" required value={form.firstName} onChange={(firstName) => set({ firstName })} maxLength={80} />
          <TextField label="Sobrenome" autoComplete="family-name" required value={form.lastName} onChange={(lastName) => set({ lastName })} maxLength={80} />
          <TextField label="Apelido" value={form.nickname} onChange={(nickname) => set({ nickname })} maxLength={40} helperText="Opcional. Sem ele, aparece seu nome completo." />
          <DatePicker label="Nascimento" required disableFuture value={form.birthDate} onChange={(value) => set({ birthDate: value })} />
          <NumberField label="Peso" unit="kg" required min={20} max={300} decimals={1} value={form.weightKg} onChange={(weightKg) => set({ weightKg })} />
          <NumberField label="Altura" unit="cm" required min={80} max={250} value={form.heightCm} onChange={(heightCm) => set({ heightCm })} />
          <Box sx={{ gridColumn: '1 / -1' }}>
            <Select label="Modalidades que quer jogar" required multiple options={optionsOf(modalityLabel)} value={form.modalities} onChange={(value) => set({ modalities: value as Modality[] })} helperText="Escolha uma ou mais. Cada uma vira uma aba com as posições dela." />
          </Box>
          {form.modalities.length > 0 && (
            <Box component="section" sx={{ gridColumn: '1 / -1' }}>
              <Typography component="h2" fontSize={16} fontWeight={700}>Suas posições</Typography>
              <Box sx={{ mb: 1.5 }}><Typography fontSize={14} textColor="text.secondary">Opcional. Marque onde você joga em cada esporte. Vale em todos os seus clubes; sem marcar, valem as que a diretoria definiu.</Typography></Box>
              <PositionPicker modalities={form.modalities} value={form.positions} onChange={(positions) => set({ positions })} />
            </Box>
          )}
          <RadioGroup label="Pé preferido" required options={optionsOf(lateralityLabel)} value={form.preferredFoot} onChange={(value) => set({ preferredFoot: value as Laterality })} />
          <RadioGroup label="Mão preferida" required options={optionsOf(lateralityLabel)} value={form.preferredHand} onChange={(value) => set({ preferredHand: value as Laterality })} />
        </Box>
        <Box><Button type="submit" disabled={pending || !isComplete}>{pending ? 'Salvando…' : 'Salvar cadastro'}</Button></Box>
      </Stack>
    </form>
  )
}
