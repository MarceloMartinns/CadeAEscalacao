import Box from '@mui/material/Box'
import Stack from '@mui/material/Stack'
import { Accordion, Alert, Button, Link, Typography } from '@tessera-ts/assets'
import { TemplateIcon } from '@tessera-ts/templates'
import { useState } from 'react'
import { Page, PageTabs } from '../../components/Page'
import { Section } from '../../components/Section'
import { guideTabs, type GuideTab, type GuideTopic } from './guide'

/** Texto do tutorial: o que está entre `**` fica em negrito. */
const rich = (text: string) => text.split('**').map((part, index) => (index % 2 ? <strong key={index}>{part}</strong> : part))

/** Tutorial do sistema, em abas por quem lê. Cada assunto abre com o passo a passo. */
export function GuidePage() {
  return (
    <Page title="Como usar o sistema" icon="info" subtitle="Escolha uma aba e clique no assunto para ver o passo a passo.">
      <PageTabs label="Partes do tutorial" tabs={guideTabs.map((tab) => ({ value: tab.value, label: tab.label, content: <Topics key={tab.value} tab={tab} /> }))} />
    </Page>
  )
}

function Topics({ tab: { title, description, icon, topics } }: { tab: GuideTab }) {
  // O primeiro já vem aberto, para mostrar que os outros também abrem.
  const [expanded, setExpanded] = useState([topics[0].id])
  const isAllOpen = expanded.length === topics.length
  return (
    <Section
      title={title} icon={icon} description={description}
      actions={<Button variant="outlined" onClick={() => setExpanded(isAllOpen ? [] : topics.map((topic) => topic.id))}>{isAllOpen ? 'Fechar todos' : 'Abrir todos'}</Button>}
    >
      <Accordion
        variant="separated" multiple borderRadius={12} fontWeight={600} expanded={expanded} onChange={setExpanded}
        items={topics.map((topic) => ({
          id: topic.id, title: topic.title, content: <Topic topic={topic} />,
          icon: <Box component="span" sx={{ display: 'inline-flex', color: 'primary.main' }}><TemplateIcon name={topic.icon} size="small" /></Box>,
        }))}
      />
    </Section>
  )
}

function Topic({ topic: { intro, steps, tip, link } }: { topic: GuideTopic }) {
  return (
    <Stack sx={{ gap: 2, maxWidth: 760, alignItems: 'flex-start' }}>
      <Typography>{rich(intro)}</Typography>
      {steps && (
        <Box component="ol" sx={{ m: 0, pl: 3, display: 'grid', gap: 1.25, lineHeight: 1.5, '& li::marker': { color: 'primary.main', fontWeight: 700 } }}>
          {steps.map((step) => <li key={step}>{rich(step)}</li>)}
        </Box>
      )}
      {tip && <Alert role="status" severity="info" title="Bom saber">{rich(tip)}</Alert>}
      {link && <Link href={link.href} fontWeight={600}>{link.label}</Link>}
    </Stack>
  )
}
