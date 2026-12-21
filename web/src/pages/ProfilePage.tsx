import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Button, Card, DatePicker, NumberField, RadioGroup, Select, TextField, Typography } from '@tessera-ts/assets'
import { useState } from 'react'
import { api, useAction, useGet } from '../api/client'
import type { Laterality, Me, Modality } from '../api/types'
import { Async } from '../components/Async'
import { Page } from '../components/Page'
import { parseDate, toIsoDate } from '../lib/format'
import { lateralityLabel, modalityLabel, optionsOf } from '../lib/labels'

export function ProfilePage() {
  const me = useGet<Me>('/api/me')
  return (
    <Page title="Meu cadastro" icon="person" subtitle="Estes dados aparecem na sua ficha para quem é do mesmo clube. E-mail e data de nascimento ficam só com você.">
      <Card padding={24} borderRadius={16}><Async query={me}>{(data) => <ProfileForm me={data} />}</Async></Card>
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
  })
  const set = (change: Partial<typeof form>) => setForm((current) => ({ ...current, ...change }))
  const birthDate = form.birthDate && !Number.isNaN(form.birthDate.getTime()) ? form.birthDate : null
  const isComplete = form.firstName && form.lastName && form.weightKg && form.heightCm && birthDate && form.preferredFoot && form.preferredHand && form.modalities.length > 0

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault()
        if (birthDate) void run(() => api.put('/api/me', { ...form, nickname: form.nickname.trim() || null, birthDate: toIsoDate(birthDate) }), 'Cadastro salvo.')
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
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: 'minmax(0, 1fr)', sm: 'repeat(2, minmax(0, 1fr))', md: 'repeat(3, minmax(0, 1fr))' } }}>
          <TextField label="Nome" autoComplete="given-name" required value={form.firstName} onChange={(firstName) => set({ firstName })} maxLength={80} />
          <TextField label="Sobrenome" autoComplete="family-name" required value={form.lastName} onChange={(lastName) => set({ lastName })} maxLength={80} />
          <TextField label="Apelido" value={form.nickname} onChange={(nickname) => set({ nickname })} maxLength={40} helperText="Opcional. Sem ele, aparece seu nome completo." />
          <DatePicker label="Data de nascimento" required disableFuture value={form.birthDate} onChange={(value) => set({ birthDate: value })} />
          <NumberField label="Peso" unit="kg" required min={20} max={300} decimals={1} value={form.weightKg} onChange={(weightKg) => set({ weightKg })} />
          <NumberField label="Altura" unit="cm" required min={80} max={250} value={form.heightCm} onChange={(heightCm) => set({ heightCm })} />
          <Box sx={{ gridColumn: '1 / -1' }}>
            <Select label="Modalidades que quer jogar" required multiple options={optionsOf(modalityLabel)} value={form.modalities} onChange={(value) => set({ modalities: value as Modality[] })} helperText="Escolha uma ou mais." />
          </Box>
          <RadioGroup label="Pé preferido" required options={optionsOf(lateralityLabel)} value={form.preferredFoot} onChange={(value) => set({ preferredFoot: value as Laterality })} />
          <RadioGroup label="Mão preferida" required options={optionsOf(lateralityLabel)} value={form.preferredHand} onChange={(value) => set({ preferredHand: value as Laterality })} />
        </Box>
        <Box><Button type="submit" disabled={pending || !isComplete}>{pending ? 'Salvando…' : 'Salvar cadastro'}</Button></Box>
      </Stack>
    </form>
  )
}
