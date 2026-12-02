'use client'

import { LoaderCircleIcon, TriangleAlertIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'

/**
 * Presentational: a failed load of the activity card (SCR-STF-03, STF-13), the first page or the next one: the
 * problem's text in an Alert with "Thử lại", disabled with a spinner while the load runs again.
 */
export function StaffActivityProblem({
  text,
  retrying = false,
  onRetry,
}: {
  text: string
  retrying?: boolean
  onRetry: () => void
}) {
  const t = useTranslations('admin')
  return (
    <Alert variant="destructive">
      <TriangleAlertIcon aria-hidden />
      <AlertDescription className="flex flex-col items-start gap-3">
        <p>{text}</p>
        <Button variant="outline" onClick={onRetry} disabled={retrying}>
          {retrying && <LoaderCircleIcon className="animate-spin" aria-hidden />}
          {t('retry')}
        </Button>
      </AlertDescription>
    </Alert>
  )
}
