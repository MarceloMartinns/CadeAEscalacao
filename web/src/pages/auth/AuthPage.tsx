import { Card, Typography } from '@tessera-ts/assets'
import { AuthPageTemplate } from '@tessera-ts/templates'
import { useEffect, type ReactNode } from 'react'
import { Outlet } from 'react-router'

/** Fundo e cartão das telas de conta. */
export function AuthPage({ children, wide }: { children?: ReactNode; wide?: boolean }) {
  useEffect(() => {
    document.title = 'Cadê a escalação?'
  }, [])

  return (
    <AuthPageTemplate
      brand={<Typography fontSize={20} fontWeight={700} textColor="#FFFFFF">Cadê a escalação?</Typography>}
      brandHref="/"
      navLinks={false}
      topBarLinks={false}
      callToAction={false}
      hideFooter
      backgroundImage="/campo.svg"
      contentColor="#FFFFFF"
      cardMaxWidth={wide ? 640 : 440}
    >
      <Card padding={24}>{children ?? <Outlet />}</Card>
    </AuthPageTemplate>
  )
}
