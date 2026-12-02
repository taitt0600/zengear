'use client'

import { LoaderCircleIcon } from 'lucide-react'
import { useTranslations } from 'next-intl'
import { Button } from '@/components/ui/button'
import { StaffActivityProblem } from './staff-activity-problem'

/**
 * Presentational: under the events of the activity card (SCR-STF-03, STF-13), how many are shown, read out when it
 * changes, then "Tải thêm" while the API has more (disabled with a spinner while loading), or the line that says the
 * list is complete. A failed "Tải thêm" keeps the rows and shows its problem with "Thử lại" in place of the button.
 */
export function StaffActivityFooter({
  count,
  hasMore,
  loadingMore,
  onLoadMore,
  problem,
}: {
  count: number
  hasMore: boolean
  loadingMore: boolean
  onLoadMore: () => void
  problem: string | null
}) {
  const t = useTranslations('staff.account.activity')
  return (
    <div className="flex flex-col items-start gap-3 pt-4">
      <p aria-live="polite" className="text-sm text-muted-foreground">
        {t('shown', { count })}
      </p>
      {problem !== null ? (
        <StaffActivityProblem text={problem} retrying={loadingMore} onRetry={onLoadMore} />
      ) : hasMore ? (
        <Button variant="outline" onClick={onLoadMore} disabled={loadingMore}>
          {loadingMore && <LoaderCircleIcon className="animate-spin" aria-hidden />}
          {t('loadMore')}
        </Button>
      ) : (
        <p className="text-sm text-muted-foreground">{t('end')}</p>
      )}
    </div>
  )
}
